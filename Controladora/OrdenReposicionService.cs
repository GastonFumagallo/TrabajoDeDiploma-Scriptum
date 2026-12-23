using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using System;
using System.Collections.Generic;
using System.Text;

namespace Controladora
{
    /// <summary>
    /// Flujo completo de las órdenes de reposición:
    /// Pendiente (borrador editable) → Solicitada (enviada al proveedor) → Recibida (impacta stock) | Cancelada.
    ///
    /// Qué permite cada estado y a cuál pasa lo decide el patrón State (<see cref="Modelo.EstadosOrden.EstadoOrdenBase"/>).
    /// Cada operación exige su permiso, toma el usuario de la sesión, bloquea la orden y compara la versión que vio el
    /// usuario: si otro la modificó antes, no guarda nada.
    /// </summary>
    public sealed class OrdenReposicionService
    {
        private static readonly Lazy<OrdenReposicionService> instancia = new(() => new OrdenReposicionService());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static OrdenReposicionService Instancia => instancia.Value;
        private OrdenReposicionService() { }

        public const string PermisoGenerar = "GenerarOrdenReposicion";
        public const string PermisoRecibir = "RegistrarRecepcionOrden";
        public const string PermisoCancelar = "CancelarOrden";
        public const string MensajeVersion = "Otro usuario modificó la orden. Se cargaron los datos actuales.";

        #region Consultas

        public async Task<List<OrdenReposicionDTO>> ObtenerOrdenesAsync(FiltroOrdenes filtro, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var query = db.OrdenesReposicion.AsNoTracking();

            if (filtro.Estado == "ACTIVAS")
                query = query.Where(o => EstadoOrden.Activos.Contains(o.OR_Estado));
            else if (!string.IsNullOrEmpty(filtro.Estado))
                query = query.Where(o => o.OR_Estado == filtro.Estado);

            if (filtro.ProveedorId is int proveedorId)
                query = query.Where(o => o.OR_PROV_ID == proveedorId);

            return await query
                .OrderByDescending(o => o.OR_Fecha)
                .Select(o => new OrdenReposicionDTO
                {
                    OrdenId = o.OR_ID,
                    Version = o.OR_Version,
                    Fecha = o.OR_Fecha,
                    Proveedor = o.OR_Proveedor.PROV_Empresa != "" ? o.OR_Proveedor.PROV_Empresa : o.OR_Proveedor.PER_Proveedor.PER_Nombre,
                    EstadoCodigo = o.OR_Estado,
                    Items = o.OR_Detalles.Count(),
                    Unidades = o.OR_Detalles.Sum(d => (int?)d.DOR_CantidadPedida) ?? 0,
                    TotalEstimado = o.OR_Detalles.Sum(d => (decimal?)(d.DOR_CantidadPedida * d.DOR_CostoUnitario)) ?? 0m,
                    Usuario = o.OR_Usuario,
                    FechaRecepcion = o.OR_FechaRecepcion,
                })
                .ToListAsync(ct);
        }

        public async Task<OrdenReposicionDetalleDTO?> ObtenerOrdenAsync(int ordenId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.OrdenesReposicion.AsNoTracking()
                .Where(o => o.OR_ID == ordenId)
                .Select(o => new OrdenReposicionDetalleDTO
                {
                    OrdenId = o.OR_ID,
                    Version = o.OR_Version,
                    Fecha = o.OR_Fecha,
                    ProveedorId = o.OR_PROV_ID,
                    EstadoCodigo = o.OR_Estado,
                    Usuario = o.OR_Usuario,
                    Observaciones = o.OR_Observaciones,
                    FechaRecepcion = o.OR_FechaRecepcion,
                    UsuarioRecepcion = o.OR_UsuarioRecepcion,
                    MotivoCancelacion = o.OR_MotivoCancelacion,
                    FechaEnvioCorreo = o.OR_FechaEnvioCorreo,
                    Items = o.OR_Detalles.Select(d => new ItemOrdenDTO
                    {
                        DetalleId = d.DOR_ID,
                        LibroId = d.LIB_ID,
                        Codigo = d.DOR_Libro.LIB_ISBN,
                        Titulo = d.DOR_Libro.LIB_Titulo,
                        StockActual = d.DOR_Libro.LIB_Stock,
                        StockOptimo = d.DOR_Libro.LIB_StockOptimo,
                        CantidadPedida = d.DOR_CantidadPedida,
                        CostoUnitario = d.DOR_CostoUnitario,
                        CantidadRecibida = d.DOR_CantidadRecibida,
                        CostoRecibido = d.DOR_CostoRecibido,
                    }).ToList(),
                })
                .FirstOrDefaultAsync(ct);
        }

        public async Task<List<ProveedorContactoDTO>> ObtenerProveedoresAsync(bool incluirInactivos, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.Proveedores.AsNoTracking()
                .Where(p => incluirInactivos || p.PROV_Activo)
                .OrderBy(p => p.PROV_Empresa).ThenBy(p => p.PER_Proveedor.PER_Nombre)
                .Select(p => new ProveedorContactoDTO
                {
                    ProveedorId = p.PROV_ID,
                    Empresa = p.PROV_Empresa,
                    Contacto = p.PER_Proveedor.PER_Nombre,
                    Telefono = p.PER_Proveedor.PER_Telefono,
                    Email = p.PER_Proveedor.PER_Mail,
                    Activo = p.PROV_Activo,
                })
                .ToListAsync(ct);
        }

        /// <summary>
        /// Arma ítems sugeridos para una orden: cantidad para llegar al stock óptimo (descontando lo ya pedido
        /// en otras órdenes activas, mínimo 1) y costo = precio pactado con el proveedor, o el último costo.
        /// </summary>
        public async Task<List<ItemOrdenDTO>> SugerirItemsAsync(IEnumerable<int> libroIds, int? proveedorId, int? excluirOrdenId = null,
            CancellationToken ct = default)
        {
            var ids = libroIds.Distinct().ToList();
            if (ids.Count == 0) return new();

            await using var db = new Libreria();
            return await db.Libros.AsNoTracking()
                .Where(l => ids.Contains(l.LIB_ID) && l.LIB_Activo)
                .OrderBy(l => l.LIB_Titulo)
                .Select(l => new
                {
                    l.LIB_ID,
                    l.LIB_ISBN,
                    l.LIB_Titulo,
                    l.LIB_Stock,
                    l.LIB_StockOptimo,
                    l.LIB_PrecioCosto,
                    PrecioProveedor = l.LIB_Proveedores.Where(pl => pl.PROV_ID == proveedorId).Select(pl => (decimal?)pl.PL_PrecioCompra).FirstOrDefault(),
                    EnPedido = db.DetallesOrdenReposicion
                        .Where(d => d.LIB_ID == l.LIB_ID && d.OR_ID != excluirOrdenId
                                 && EstadoOrden.Activos.Contains(d.DOR_Orden.OR_Estado))
                        .Sum(d => (int?)d.DOR_CantidadPedida) ?? 0,
                })
                .Select(x => new ItemOrdenDTO
                {
                    LibroId = x.LIB_ID,
                    Codigo = x.LIB_ISBN,
                    Titulo = x.LIB_Titulo,
                    StockActual = x.LIB_Stock,
                    StockOptimo = x.LIB_StockOptimo,
                    CantidadPedida = x.LIB_StockOptimo - x.LIB_Stock - x.EnPedido > 1 ? x.LIB_StockOptimo - x.LIB_Stock - x.EnPedido : 1,
                    CostoUnitario = x.PrecioProveedor ?? x.LIB_PrecioCosto,
                })
                .ToListAsync(ct);
        }

        /// <summary>Precio pactado de cada libro con un proveedor (para recalcular costos al cambiar de proveedor).</summary>
        public async Task<Dictionary<int, decimal>> ObtenerPreciosProveedorAsync(int proveedorId, IEnumerable<int> libroIds, CancellationToken ct = default)
        {
            var ids = libroIds.Distinct().ToList();
            await using var db = new Libreria();
            return await db.ProveedoresLibros.AsNoTracking()
                .Where(pl => pl.PROV_ID == proveedorId && ids.Contains(pl.LIB_ID))
                .ToDictionaryAsync(pl => pl.LIB_ID, pl => pl.PL_PrecioCompra, ct);
        }

        #endregion

        #region Crear / editar / generar

        /// <summary>Crea una orden nueva o actualiza una existente (sólo si sigue en Pendiente). Reemplaza todos sus ítems.</summary>
        public async Task<ResultadoOperacion> GuardarAsync(GuardarOrdenSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoGenerar);
            string usuario = UsuarioDeSesion();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);   // si se sale sin Commit, no queda nada

            OrdenReposicion orden;
            if (s.OrdenId is int ordenId)
            {
                var (existente, rechazo) = await BloquearAsync(db, ordenId, s.Version, ct);
                if (existente == null) return rechazo!;
                if (existente.Editar() is string motivo) return ResultadoOperacion.Error(motivo);
                orden = existente;
                db.DetallesOrdenReposicion.RemoveRange(orden.OR_Detalles);
                orden.OR_Detalles.Clear();
            }
            else
            {
                orden = new OrdenReposicion { OR_Fecha = DateTime.Now, OR_Usuario = usuario };
                db.OrdenesReposicion.Add(orden);
            }

            if (await EscribirAsync(db, orden, s, ct) is string impedimento) return ResultadoOperacion.Error(impedimento);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(orden.OR_ID);
        }

        /// <summary>Carga en la orden el proveedor, las observaciones y los ítems, ya validados. Devuelve el impedimento, si lo hay.</summary>
        private static async Task<string?> EscribirAsync(Libreria db, OrdenReposicion orden, GuardarOrdenSolicitud s, CancellationToken ct)
        {
            if (Validar(s) is string error) return error;

            // Si el mismo libro vino dos veces, se suman las cantidades (y se toma el último costo).
            var items = s.Items
                .GroupBy(i => i.LibroId)
                .Select(g => (LibroId: g.Key, Cantidad: g.Sum(i => i.Cantidad), Costo: g.Last().CostoUnitario))
                .ToList();

            if (!await db.Proveedores.AnyAsync(p => p.PROV_ID == s.ProveedorId && p.PROV_Activo, ct))
                return "El proveedor seleccionado no existe o está dado de baja.";
            var ids = items.Select(i => i.LibroId).ToList();
            if (await db.Libros.CountAsync(l => ids.Contains(l.LIB_ID) && l.LIB_Activo, ct) != ids.Count)
                return "Uno o más libros de la orden no existen o están dados de baja.";

            orden.OR_PROV_ID = s.ProveedorId;
            orden.OR_Observaciones = string.IsNullOrWhiteSpace(s.Observaciones) ? null : s.Observaciones.Trim();
            foreach (var (libroId, cantidad, costo) in items)
                orden.OR_Detalles.Add(new DetalleOrdenReposicion
                {
                    LIB_ID = libroId,
                    DOR_CantidadPedida = cantidad,
                    DOR_CostoUnitario = Math.Round(costo, 2),
                });
            return null;
        }

        /// <summary>
        /// Trae la orden bloqueada hasta el final de la transacción: nadie más puede cambiarla mientras tanto. Si no es la
        /// versión que vio el usuario, la rechaza. Suma 1 a la versión, así que quien la llama tiene que guardar un cambio.
        /// </summary>
        private static async Task<(OrdenReposicion? Orden, ResultadoOperacion? Rechazo)> BloquearAsync(
            Libreria db, int ordenId, int version, CancellationToken ct)
        {
            var orden = await db.OrdenesReposicion
                .FromSqlInterpolated($"SELECT * FROM OrdenesReposicion WITH (UPDLOCK, ROWLOCK) WHERE OR_ID = {ordenId}")
                .Include(o => o.OR_Detalles)
                .FirstOrDefaultAsync(ct);
            if (orden == null) return (null, ResultadoOperacion.Error("La orden ya no existe."));
            if (orden.OR_Version != version) return (null, ResultadoOperacion.Conflicto(MensajeVersion));
            orden.OR_Version++;
            return (orden, null);
        }

        private static string UsuarioDeSesion() =>
            Sesion.Instancia.Usuario?.USU_Nombre ?? throw new AccesoDenegadoException("sesión iniciada");

        private static string? Validar(GuardarOrdenSolicitud s)
        {
            if (s.ProveedorId <= 0) return "Seleccione un proveedor.";
            if (s.Items.Count == 0) return "La orden no tiene ítems.";
            if (s.Items.Any(i => i.Cantidad <= 0)) return "Todas las cantidades deben ser mayores a cero.";
            if (s.Items.Any(i => i.CostoUnitario < 0)) return "Los costos no pueden ser negativos.";
            if (s.Observaciones?.Length > 500) return "Las observaciones no pueden superar los 500 caracteres.";
            return null;
        }

        /// <summary>
        /// Genera borradores automáticos para los libros indicados: una orden por proveedor habitual
        /// (el de menor precio pactado). Se crean todos o ninguno: si uno no se puede, se informa cuál y por qué.
        /// Los libros sin proveedor asociado se informan y no se incluyen.
        /// </summary>
        public async Task<ResultadoBorradores> GenerarBorradoresAsync(IEnumerable<int> libroIds, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoGenerar);
            string usuario = UsuarioDeSesion();
            var ids = libroIds.Distinct().ToList();

            await using var db = new Libreria();
            var libros = await db.Libros.AsNoTracking()
                .Where(l => ids.Contains(l.LIB_ID) && l.LIB_Activo)
                .Select(l => new
                {
                    l.LIB_ID,
                    l.LIB_Titulo,
                    Proveedor = l.LIB_Proveedores.Where(pl => pl.PL_Proveedor.PROV_Activo).OrderBy(pl => pl.PL_PrecioCompra)
                        .Select(pl => new
                        {
                            Id = pl.PROV_ID,
                            Nombre = pl.PL_Proveedor.PROV_Empresa != "" ? pl.PL_Proveedor.PROV_Empresa : pl.PL_Proveedor.PER_Proveedor.PER_Nombre,
                        }).FirstOrDefault(),
                })
                .ToListAsync(ct);
            var sinProveedor = libros.Where(l => l.Proveedor == null).Select(l => l.LIB_Titulo).ToList();

            var ordenes = new List<OrdenReposicion>();
            foreach (var grupo in libros.Where(l => l.Proveedor != null).GroupBy(l => l.Proveedor!.Id))
            {
                var items = await SugerirItemsAsync(grupo.Select(l => l.LIB_ID), grupo.Key, ct: ct);
                var orden = new OrdenReposicion { OR_Fecha = DateTime.Now, OR_Usuario = usuario };
                var error = await EscribirAsync(db, orden, new GuardarOrdenSolicitud
                {
                    ProveedorId = grupo.Key,
                    Observaciones = "Generada automáticamente desde Inventario.",
                    Items = items.Select(i => (i.LibroId, i.CantidadPedida, i.CostoUnitario)).ToList(),
                }, ct);
                if (error != null)
                    return new ResultadoBorradores(Array.Empty<int>(), sinProveedor, $"{grupo.First().Proveedor!.Nombre}: {error}");
                ordenes.Add(orden);
            }

            db.OrdenesReposicion.AddRange(ordenes);
            await db.SaveChangesAsync(ct);   // un solo guardado: EF lo hace en una transacción
            return new ResultadoBorradores(ordenes.Select(o => o.OR_ID).ToList(), sinProveedor, null);
        }

        #endregion

        #region Cambios de estado

        /// <summary>
        /// Emite la orden. Sin correo, sólo la pasa a Solicitada. Con correo son tres pasos: la marca Solicitada y lo confirma,
        /// envía el correo fuera de toda transacción (no se puede deshacer) y guarda la fecha de envío. Así el proveedor nunca
        /// recibe un pedido que otro usuario acaba de cancelar. Si el correo no sale, la orden vuelve a borrador y se
        /// devuelve el motivo (la pantalla ofrece marcarla igual).
        /// </summary>
        public async Task<ResultadoOperacion> EmitirAsync(int ordenId, int version, bool enviarEmail, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoGenerar);
            SolicitudReposicionEmail? correo = null;

            await using (var db = new Libreria())
            await using (var tx = await db.Database.BeginTransactionAsync(ct))
            {
                var (orden, rechazo) = await BloquearAsync(db, ordenId, version, ct);
                if (orden == null) return rechazo!;
                if (orden.Emitir(DateTime.Now) is string motivo) return ResultadoOperacion.Error(motivo);
                if (enviarEmail)
                {
                    correo = await ArmarCorreoAsync(db, ordenId, ct);
                    if (string.IsNullOrWhiteSpace(correo.EmailProveedor))
                        return ResultadoOperacion.Error("El proveedor no tiene un email cargado.");
                }
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            if (correo == null) return ResultadoOperacion.Ok(ordenId, "Orden marcada como solicitada.");

            // Desde acá no se cancela: hay que saber si el correo salió y dejar la orden como corresponde.
            string? error;
            try
            {
                error = await EnviarCorreo(correo, CancellationToken.None);
            }
            catch
            {
                await RevertirEmisionAsync(ordenId, version + 1);
                throw;
            }
            if (error != null)
            {
                await RevertirEmisionAsync(ordenId, version + 1);
                return ResultadoOperacion.Error(error);
            }

            // Es sólo un dato informativo: no cambia la versión, para no rechazarle la recepción a quien ya abrió la orden.
            await using var ctx = new Libreria();
            await ctx.OrdenesReposicion.Where(o => o.OR_ID == ordenId)
                .ExecuteUpdateAsync(u => u.SetProperty(o => o.OR_FechaEnvioCorreo, DateTime.Now), CancellationToken.None);
            return ResultadoOperacion.Ok(ordenId, "Orden emitida y enviada al proveedor.");
        }

        /// <summary>Envío del correo al proveedor. Las pruebas lo reemplazan para no mandar correos.</summary>
        internal Func<SolicitudReposicionEmail, CancellationToken, Task<string?>> EnviarCorreo { get; set; } =
            ServiciosOrdenReposicion.EnviarSolicitudReposicionAsync;

        private static async Task<SolicitudReposicionEmail> ArmarCorreoAsync(Libreria db, int ordenId, CancellationToken ct)
        {
            var orden = await db.OrdenesReposicion.AsNoTracking()
                .Where(o => o.OR_ID == ordenId)
                .Select(o => new
                {
                    Email = o.OR_Proveedor.PER_Proveedor.PER_Mail,
                    Nombre = o.OR_Proveedor.PROV_Empresa != "" ? o.OR_Proveedor.PROV_Empresa : o.OR_Proveedor.PER_Proveedor.PER_Nombre,
                    o.OR_Observaciones,
                    Items = o.OR_Detalles.Select(d => new { d.DOR_Libro.LIB_Titulo, d.DOR_Libro.LIB_ISBN, d.DOR_CantidadPedida }).ToList(),
                })
                .SingleAsync(ct);
            return new SolicitudReposicionEmail
            {
                NumeroOrden = OrdenReposicion.FormatearNumero(ordenId),
                EmailProveedor = orden.Email,
                NombreProveedor = orden.Nombre,
                Observaciones = orden.OR_Observaciones,
                Items = orden.Items.Select(i => (i.LIB_Titulo, i.LIB_ISBN, i.DOR_CantidadPedida)).ToList(),
            };
        }

        /// <summary>Vuelve a borrador una emisión cuyo correo no salió, sólo si nadie cambió la orden mientras tanto.</summary>
        private static async Task RevertirEmisionAsync(int ordenId, int version)
        {
            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync();
            var (orden, _) = await BloquearAsync(db, ordenId, version, CancellationToken.None);
            if (orden == null || orden.RevertirEmision() != null) return;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        /// <summary>
        /// Registra la recepción de mercadería en una única transacción atómica:
        /// 1) pasa la orden a Recibida (sólo si estaba activa: evita doble recepción),
        /// 2) guarda cantidad y costo real recibidos por ítem,
        /// 3) suma stock con su movimiento de historial,
        /// 4) opcionalmente actualiza el último costo del libro y el precio pactado con el proveedor.
        /// La recepción cierra la orden aunque sea parcial (lo no recibido queda registrado como diferencia).
        /// </summary>
        public async Task<ResultadoOperacion> RecibirAsync(RecepcionOrdenSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoRecibir);
            string usuario = UsuarioDeSesion();

            if (s.Lineas.Any(l => l.CantidadRecibida < 0 || l.CostoRecibido < 0))
                return ResultadoOperacion.Error("Las cantidades y costos recibidos no pueden ser negativos.");
            if (s.Lineas.Sum(l => l.CantidadRecibida) <= 0)
                return ResultadoOperacion.Error("No se recibió ninguna unidad. Si la mercadería no va a llegar, cancele la orden.");

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);   // si se sale sin Commit, no queda nada

            var (orden, rechazo) = await BloquearAsync(db, s.OrdenId, s.Version, ct);
            if (orden == null) return rechazo!;
            if (orden.Recibir(DateTime.Now, usuario, quedaPendiente: false) is string motivo) return ResultadoOperacion.Error(motivo);

            var ids = orden.OR_Detalles.Select(d => d.LIB_ID).ToList();
            await db.Libros.Where(l => ids.Contains(l.LIB_ID)).LoadAsync(ct);
            string referencia = OrdenReposicion.FormatearNumero(orden.OR_ID);
            var lineas = s.Lineas.ToDictionary(l => l.DetalleId);

            // Siempre en el mismo orden de libros: dos recepciones simultáneas no se bloquean entre sí.
            foreach (var detalle in orden.OR_Detalles.OrderBy(d => d.LIB_ID))
            {
                // Una línea que la UI no mandó se considera no recibida.
                var (_, cantidad, costo) = lineas.TryGetValue(detalle.DOR_ID, out var l) ? l : (detalle.DOR_ID, 0, detalle.DOR_CostoUnitario);
                detalle.DOR_CantidadRecibida = cantidad;
                detalle.DOR_CostoRecibido = Math.Round(costo, 2);

                if (cantidad <= 0) continue;

                var mov = await RegistroStock.AplicarAsync(db, detalle.LIB_ID, cantidad, TipoMovimientoStock.RecepcionOrden,
                    usuario, motivo: "Recepción de mercadería",
                    observacion: cantidad != detalle.DOR_CantidadPedida ? $"Pedido {detalle.DOR_CantidadPedida}, recibido {cantidad}" : null,
                    referencia: referencia, ct: ct);
                if (mov != null) db.MovimientosStock.Add(mov);

                if (s.ActualizarCostos)
                    await ActualizarCostoAsync(db, detalle.DOR_Libro, orden.OR_PROV_ID, Math.Round(costo, 2), referencia, ct);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            int recibidas = orden.OR_Detalles.Sum(d => d.DOR_CantidadRecibida ?? 0);
            int pedidas = orden.OR_Detalles.Sum(d => d.DOR_CantidadPedida);
            return ResultadoOperacion.Ok(orden.OR_ID, recibidas == pedidas
                ? $"Recepción completa: {recibidas} unidades ingresadas al stock."
                : $"Recepción parcial: {recibidas} de {pedidas} unidades ingresadas al stock.");
        }

        /// <summary>Actualiza el último costo del libro y el precio pactado con el proveedor (o crea la asociación).</summary>
        private static async Task ActualizarCostoAsync(Libreria db, Libro libro, int proveedorId, decimal costo, string? referencia, CancellationToken ct)
        {
            if (libro.LIB_PrecioCosto != costo)
            {
                // Trazabilidad del costo que actualiza la recepción.
                var filas = AuditoriaLibros.Comparar(
                    new Dictionary<string, string?> { ["Precio de costo"] = AuditoriaLibros.Moneda(libro.LIB_PrecioCosto) },
                    new Dictionary<string, string?> { ["Precio de costo"] = AuditoriaLibros.Moneda(costo) },
                    OperacionAuditoriaLibro.RecepcionOrden, AuditoriaLibros.UsuarioActual, DateTime.Now, referencia);
                AuditoriaLibros.Registrar(db, libro, filas);
                libro.LIB_PrecioCosto = costo;
            }

            var asociacion = await db.ProveedoresLibros.FirstOrDefaultAsync(pl => pl.PROV_ID == proveedorId && pl.LIB_ID == libro.LIB_ID, ct);
            if (asociacion == null)
                db.ProveedoresLibros.Add(new ProveedorLibro { PROV_ID = proveedorId, LIB_ID = libro.LIB_ID, PL_PrecioCompra = costo });
            else if (asociacion.PL_PrecioCompra != costo)
                asociacion.PL_PrecioCompra = costo;
        }

        public async Task<ResultadoOperacion> CancelarAsync(int ordenId, int version, string motivo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoCancelar);
            string usuario = UsuarioDeSesion();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var (orden, rechazo) = await BloquearAsync(db, ordenId, version, ct);
            if (orden == null) return rechazo!;
            if (orden.Cancelar(DateTime.Now, usuario, motivo) is string impedimento) return ResultadoOperacion.Error(impedimento);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(ordenId, "Orden cancelada.");
        }

        #endregion
    }
}
