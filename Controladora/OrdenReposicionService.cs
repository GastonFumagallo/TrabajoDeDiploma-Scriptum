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
    /// Pendiente (borrador editable) → Solicitada (pedida al proveedor) → Recibida parcialmente → Recibida, o Cancelada.
    /// Cada entrega suma stock y queda registrada aparte (<see cref="RecepcionOrden"/>). Si se cargó mal, se anula: el stock sale y
    /// la orden puede reabrirse. Todo total de lo recibido excluye las anuladas.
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
        public const string PermisoAnularRecepcion = "AnularRecepcionOrden";
        public const string MensajeVersion = "Otro usuario modificó la orden. Se cargaron los datos actuales.";
        private const string SinEmail = "El proveedor no tiene un email cargado.";

        #region Consultas

        public async Task<List<OrdenReposicionDTO>> ObtenerOrdenesAsync(FiltroOrdenes filtro, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var query = db.OrdenesReposicion.AsNoTracking();

            if (filtro.Estado == "ACTIVAS")
                query = query.Where(o => EstadoOrden.Activos.Contains(o.OR_Estado));
            else if (filtro.Estado == "ATRASADAS")
                query = query.Where(OrdenReposicion.EstaAtrasada(DateTime.Today));
            else if (!string.IsNullOrEmpty(filtro.Estado))
                query = query.Where(o => o.OR_Estado == filtro.Estado);

            if (filtro.ProveedorId is int proveedorId)
                query = query.Where(o => o.OR_PROV_ID == proveedorId);

            // Las atrasadas, de la más vieja a la más nueva: son las que hay que reclamar primero.
            query = filtro.Estado == "ATRASADAS"
                ? query.OrderBy(o => o.OR_FechaPrometida).ThenBy(o => o.OR_ID)
                : query.OrderByDescending(o => o.OR_Fecha);

            return await query
                .Select(o => new OrdenReposicionDTO
                {
                    OrdenId = o.OR_ID,
                    Version = o.OR_Version,
                    Fecha = o.OR_Fecha,
                    Proveedor = o.OR_Proveedor.PROV_Empresa != "" ? o.OR_Proveedor.PROV_Empresa : o.OR_Proveedor.PER_Proveedor.PER_Nombre,
                    EstadoCodigo = o.OR_Estado,
                    Items = o.OR_Detalles.Count(),
                    Unidades = o.OR_Detalles.Sum(d => (int?)d.DOR_CantidadPedida) ?? 0,
                    UnidadesRecibidas = o.OR_Recepciones.Where(r => !r.REC_Anulada).SelectMany(r => r.REC_Detalles).Sum(d => (int?)d.DRE_Cantidad) ?? 0,
                    TotalEstimado = o.OR_Detalles.Sum(d => (decimal?)(d.DOR_CantidadPedida * d.DOR_CostoUnitario)) ?? 0m,
                    Usuario = o.OR_Usuario,
                    FechaRecepcion = o.OR_FechaRecepcion,
                    FechaPrometida = o.OR_FechaPrometida,
                })
                .ToListAsync(ct);
        }

        /// <summary>Cuántas órdenes siguen abiertas y cuántas de ellas están atrasadas, sin importar qué filtro tenga la lista.</summary>
        public async Task<(int Activas, int Atrasadas)> ContarActivasAsync(CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return (await db.OrdenesReposicion.CountAsync(o => EstadoOrden.Activos.Contains(o.OR_Estado), ct),
                    await db.OrdenesReposicion.CountAsync(OrdenReposicion.EstaAtrasada(DateTime.Today), ct));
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
                    MotivoCierre = o.OR_MotivoCierre,
                    MontoRecibido = o.OR_Recepciones.Where(r => !r.REC_Anulada).SelectMany(r => r.REC_Detalles).Sum(d => (decimal?)(d.DRE_Cantidad * d.DRE_Costo)) ?? 0m,
                    UltimoEnvio = o.OR_Envios.OrderByDescending(e => e.ENV_ID).Select(e => new EnvioOrdenDTO
                    {
                        Fecha = e.ENV_Fecha, Tipo = e.ENV_Tipo, Usuario = e.ENV_Usuario, Email = e.ENV_Email, Nota = e.ENV_Nota,
                    }).FirstOrDefault(),
                    PedidoEnviado = o.OR_Envios.Any(e => e.ENV_Tipo == TipoEnvioOrden.Pedido),
                    TieneRecepciones = o.OR_Recepciones.Any(),
                    FechaPedido = o.OR_FechaSolicitud ?? o.OR_Fecha,
                    FechaPrometida = o.OR_FechaPrometida,
                    FechaPrometidaOriginal = o.OR_FechaPrometidaOriginal,
                    MotivoCambioFecha = o.OR_MotivoCambioFecha,
                    UsuarioCambioFecha = o.OR_UsuarioCambioFecha,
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
                        YaRecibida = d.DOR_Recepciones.Where(r => !r.DRE_Recepcion.REC_Anulada).Sum(r => (int?)r.DRE_Cantidad) ?? 0,
                        UltimoCosto = d.DOR_Recepciones.Where(r => !r.DRE_Recepcion.REC_Anulada).OrderByDescending(r => r.DRE_ID)
                            .Select(r => (decimal?)r.DRE_Costo).FirstOrDefault(),
                    }).ToList(),
                })
                .FirstOrDefaultAsync(ct);
        }

        /// <summary>Entregas de una orden, de la primera a la última, también las anuladas.</summary>
        public async Task<List<RecepcionDTO>> ObtenerRecepcionesAsync(int ordenId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.RecepcionesOrden.AsNoTracking()
                .Where(r => r.OR_ID == ordenId)
                .OrderBy(r => r.REC_Fecha).ThenBy(r => r.REC_ID)
                .Select(r => new RecepcionDTO
                {
                    Fecha = r.REC_Fecha,
                    Usuario = r.REC_Usuario,
                    Remito = r.REC_Remito,
                    RecepcionId = r.REC_ID,
                    Anulada = r.REC_Anulada,
                    FechaAnulacion = r.REC_FechaAnulacion,
                    UsuarioAnulacion = r.REC_UsuarioAnulacion,
                    MotivoAnulacion = r.REC_MotivoAnulacion,
                    CambioCostos = r.REC_Detalles.Any(d => d.DRE_CostoAnterior != null),
                    Lineas = r.REC_Detalles.OrderBy(d => d.DRE_Item.DOR_Libro.LIB_Titulo).Select(d => new LineaRecepcionDTO
                    {
                        Titulo = d.DRE_Item.DOR_Libro.LIB_Titulo,
                        Cantidad = d.DRE_Cantidad,
                        Costo = d.DRE_Costo,
                        StockActual = d.DRE_Item.DOR_Libro.LIB_Stock,
                    }).ToList(),
                })
                .ToListAsync(ct);
        }

        /// <summary>Correos que salieron por la orden, el más nuevo primero.</summary>
        public async Task<List<EnvioOrdenDTO>> ObtenerEnviosAsync(int ordenId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.EnviosOrden.AsNoTracking()
                .Where(e => e.OR_ID == ordenId)
                .OrderByDescending(e => e.ENV_ID)
                .Select(e => new EnvioOrdenDTO { Fecha = e.ENV_Fecha, Tipo = e.ENV_Tipo, Usuario = e.ENV_Usuario, Email = e.ENV_Email, Nota = e.ENV_Nota })
                .ToListAsync(ct);
        }

        /// <summary>El pedido en PDF, con los datos guardados. null si la orden ya no existe.</summary>
        public async Task<(string NombreArchivo, byte[] Contenido)?> GenerarPdfAsync(int ordenId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await LeerPedidoAsync(db, ordenId, ct) is { } pedido ? ArmarPdf(pedido) : null;
        }

        /// <summary>Lo que se le comunica al proveedor, en el PDF o por correo.</summary>
        private sealed record PedidoGuardado(string Numero, int Version, string Estado, DateTime Fecha, DateTime? FechaPrometida, string? Observaciones,
            string Proveedor, string? Cuit, string Email, bool YaEnviado, List<(string Titulo, string? Codigo, int Cantidad, int Recibido)> Items);

        private static async Task<PedidoGuardado?> LeerPedidoAsync(Libreria db, int ordenId, CancellationToken ct)
        {
            var o = await db.OrdenesReposicion.AsNoTracking()
                .Where(x => x.OR_ID == ordenId)
                .Select(x => new
                {
                    x.OR_Version,
                    x.OR_Estado,
                    Fecha = x.OR_FechaSolicitud ?? x.OR_Fecha,
                    x.OR_FechaPrometida,
                    x.OR_Observaciones,
                    Proveedor = x.OR_Proveedor.PROV_Empresa != "" ? x.OR_Proveedor.PROV_Empresa : x.OR_Proveedor.PER_Proveedor.PER_Nombre,
                    Cuit = x.OR_Proveedor.PROV_CUIT,
                    Email = x.OR_Proveedor.PER_Proveedor.PER_Mail,
                    YaEnviado = x.OR_Envios.Any(e => e.ENV_Tipo == TipoEnvioOrden.Pedido),
                    Items = x.OR_Detalles.OrderBy(d => d.DOR_ID).Select(d => new
                    {
                        d.DOR_Libro.LIB_Titulo,
                        d.DOR_Libro.LIB_ISBN,
                        d.DOR_CantidadPedida,
                        Recibido = d.DOR_Recepciones.Where(r => !r.DRE_Recepcion.REC_Anulada).Sum(r => (int?)r.DRE_Cantidad) ?? 0,
                    }).ToList(),
                })
                .SingleOrDefaultAsync(ct);
            return o == null ? null : new PedidoGuardado(OrdenReposicion.FormatearNumero(ordenId), o.OR_Version, o.OR_Estado, o.Fecha, o.OR_FechaPrometida,
                o.OR_Observaciones, o.Proveedor, o.Cuit, o.Email, o.YaEnviado,
                o.Items.Select(i => (i.LIB_Titulo, i.LIB_ISBN, i.DOR_CantidadPedida, i.Recibido)).ToList());
        }

        private static (string NombreArchivo, byte[] Contenido) ArmarPdf(PedidoGuardado p) =>
            ($"{p.Numero}.pdf", PedidoPdf.Crear(new DatosPedidoPdf(p.Numero, p.Fecha, p.Estado, p.Proveedor, p.Cuit, p.Observaciones, p.FechaPrometida, p.Items)));

        public async Task<List<ProveedorContactoDTO>> ObtenerProveedoresAsync(bool incluirInactivos, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var proveedores = await db.Proveedores.AsNoTracking()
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
                    PlazoEntregaDias = p.PROV_PlazoEntregaDias,
                })
                .ToListAsync(ct);
            var plazos = await PlazosProveedor.MedirAsync(db, ct: ct);
            foreach (var p in proveedores) p.PlazoReal = plazos.GetValueOrDefault(p.ProveedorId);
            return proveedores;
        }

        /// <summary>
        /// Arma ítems sugeridos para una orden: cantidad para llegar al stock óptimo (descontando lo que
        /// falta llegar de otras órdenes activas, mínimo 1) y costo = precio pactado con el proveedor, o el último costo.
        /// </summary>
        public async Task<List<ItemOrdenDTO>> SugerirItemsAsync(IEnumerable<int> libroIds, int? proveedorId, int? excluirOrdenId = null,
            CancellationToken ct = default)
        {
            var ids = libroIds.Distinct().ToList();
            if (ids.Count == 0) return new();

            await using var db = new Libreria();
            var enPedido = await StockEnPedido.PorLibroAsync(db, ids, excluirOrdenId, ct);
            var libros = await db.Libros.AsNoTracking()
                .Where(l => ids.Contains(l.LIB_ID) && l.LIB_Activo)
                .OrderBy(l => l.LIB_Titulo)
                .Select(l => new ItemOrdenDTO
                {
                    LibroId = l.LIB_ID,
                    Codigo = l.LIB_ISBN,
                    Titulo = l.LIB_Titulo,
                    StockActual = l.LIB_Stock,
                    StockOptimo = l.LIB_StockOptimo,
                    CostoUnitario = l.LIB_Proveedores.Where(pl => pl.PROV_ID == proveedorId).Select(pl => (decimal?)pl.PL_PrecioCompra).FirstOrDefault()
                                    ?? l.LIB_PrecioCosto,
                })
                .ToListAsync(ct);
            foreach (var l in libros)
                l.CantidadPedida = Math.Max(1, l.StockOptimo - l.StockActual - enPedido.GetValueOrDefault(l.LibroId));
            return libros;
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
                    Proveedor = l.LIB_Proveedores.Where(pl => pl.PL_Proveedor.PROV_Activo)
                        .OrderByDescending(pl => pl.PL_Habitual).ThenBy(pl => pl.PL_PrecioCompra).ThenBy(pl => pl.PROV_ID)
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
        /// envía el correo fuera de toda transacción (no se puede deshacer) y lo guarda en el historial. Así el proveedor nunca
        /// recibe un pedido que otro usuario acaba de cancelar. Si el correo no sale, la orden vuelve a borrador y se
        /// devuelve el motivo (la pantalla ofrece marcarla igual).
        /// </summary>
        /// <param name="fechaPrometida">Cuándo dijo el proveedor que entrega, o null si no se sabe.</param>
        public async Task<ResultadoOperacion> EmitirAsync(int ordenId, int version, bool enviarEmail, DateTime? fechaPrometida = null,
            CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoGenerar);
            string usuario = UsuarioDeSesion();
            SolicitudReposicionEmail? correo = null;

            await using (var db = new Libreria())
            await using (var tx = await db.Database.BeginTransactionAsync(ct))
            {
                var (orden, rechazo) = await BloquearAsync(db, ordenId, version, ct);
                if (orden == null) return rechazo!;
                if (orden.Emitir(DateTime.Now, fechaPrometida) is string motivo) return ResultadoOperacion.Error(motivo);
                await db.SaveChangesAsync(ct);
                if (enviarEmail)
                {
                    correo = ArmarCorreo((await LeerPedidoAsync(db, ordenId, ct))!, TipoEnvioOrden.Pedido, null);   // ya con lo que se acaba de emitir
                    if (string.IsNullOrWhiteSpace(correo.EmailProveedor)) return ResultadoOperacion.Error(SinEmail);
                }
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
                await IntentarAsync(() => RevertirEmisionAsync(ordenId, version + 1));   // el error que importa es el del envío
                throw;
            }
            if (error != null)
            {
                bool revertida = false;
                bool respondio = await IntentarAsync(async () => revertida = await RevertirEmisionAsync(ordenId, version + 1));
                return ResultadoOperacion.Error(revertida ? error : respondio ?
                    $"{error}\n\nOtro usuario cambió la orden mientras se enviaba el correo, así que no volvió a borrador. Revise cómo quedó." :
                    $"{error}\n\nLa orden quedó como solicitada: no se pudo volver a borrador.");
            }

            // Es sólo un dato informativo: no cambia la versión, para no rechazarle la recepción a quien ya abrió la orden.
            bool registrado = await IntentarAsync(() => RegistrarEnvioAsync(ordenId, TipoEnvioOrden.Pedido, usuario, correo.EmailProveedor, null));
            return ResultadoOperacion.Ok(ordenId, registrado
                ? "Orden emitida y enviada al proveedor."
                : "El correo se envió al proveedor: no hace falta repetir el pedido. No se pudo guardar el envío en el historial.");
        }

        /// <summary>
        /// Le manda otro correo al proveedor por una orden que espera mercadería: el pedido de nuevo, o el reclamo de lo que
        /// falta si está atrasada. No cambia la orden. Sólo queda en el historial si salió.
        /// </summary>
        /// <param name="tipo">Ver <see cref="TipoEnvioOrden"/>.</param>
        public async Task<ResultadoOperacion> EnviarCorreoAsync(int ordenId, int version, string tipo, string? nota, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoGenerar);
            string usuario = UsuarioDeSesion();
            nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
            if (nota?.Length > EnvioOrden.MaximoNota)
                return ResultadoOperacion.Error($"La nota puede tener hasta {EnvioOrden.MaximoNota} caracteres.");

            PedidoGuardado? pedido;
            await using (var db = new Libreria())
                pedido = await LeerPedidoAsync(db, ordenId, ct);
            if (pedido == null) return ResultadoOperacion.Error("La orden ya no existe.");
            if (pedido.Version != version) return ResultadoOperacion.Conflicto(MensajeVersion);
            if (!EstadoOrden.EnEspera.Contains(pedido.Estado))
                return ResultadoOperacion.Error($"La orden está {EstadoOrden.Descripcion(pedido.Estado).ToLower()} y no espera mercadería.");
            var correo = ArmarCorreo(pedido, tipo, nota);
            if (tipo == TipoEnvioOrden.Reclamo && correo.DiasAtraso == 0) return ResultadoOperacion.Error("La orden no está atrasada.");
            if (string.IsNullOrWhiteSpace(correo.EmailProveedor)) return ResultadoOperacion.Error(SinEmail);

            // Desde acá no se cancela: hay que saber si el correo salió.
            if (await EnviarCorreo(correo, CancellationToken.None) is string error) return ResultadoOperacion.Error(error);
            bool registrado = await IntentarAsync(() => RegistrarEnvioAsync(ordenId, tipo, usuario, correo.EmailProveedor, nota));
            return ResultadoOperacion.Ok(ordenId, !registrado
                ? "El correo se envió al proveedor: no hace falta repetirlo. No se pudo guardar el envío en el historial."
                : tipo == TipoEnvioOrden.Reclamo ? $"Reclamo enviado a {correo.EmailProveedor}." : $"Pedido enviado a {correo.EmailProveedor}.");
        }

        private static async Task RegistrarEnvioAsync(int ordenId, string tipo, string usuario, string email, string? nota)
        {
            await using var db = new Libreria();
            db.EnviosOrden.Add(new EnvioOrden
            {
                OR_ID = ordenId,
                ENV_Fecha = DateTime.Now,
                ENV_Tipo = tipo,
                ENV_Usuario = usuario,
                ENV_Email = email.Length > EnvioOrden.MaximoEmail ? email[..EnvioOrden.MaximoEmail] : email,
                ENV_Nota = nota,
            });
            await db.SaveChangesAsync();
        }

        /// <summary>
        /// Para lo que sigue a un correo ya enviado o fallido: si la base no responde, no tiene que tapar lo que pasó con el envío.
        /// </summary>
        private static async Task<bool> IntentarAsync(Func<Task> accion)
        {
            try
            {
                await accion();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Envío del correo al proveedor. Las pruebas lo reemplazan para no mandar correos.</summary>
        internal Func<SolicitudReposicionEmail, CancellationToken, Task<string?>> EnviarCorreo { get; set; } =
            ServiciosOrdenReposicion.EnviarSolicitudReposicionAsync;

        /// <summary>El pedido va con el PDF. El reclamo lleva sólo lo que falta y sin PDF, que lista el pedido completo.</summary>
        private static SolicitudReposicionEmail ArmarCorreo(PedidoGuardado p, string tipo, string? nota)
        {
            bool reclamo = tipo == TipoEnvioOrden.Reclamo;
            return new SolicitudReposicionEmail
            {
                NumeroOrden = p.Numero,
                EmailProveedor = p.Email,
                NombreProveedor = p.Proveedor,
                Observaciones = p.Observaciones,
                Tipo = tipo,
                EsReenvio = p.YaEnviado,
                FechaPrometida = p.FechaPrometida,
                DiasAtraso = OrdenReposicion.DiasDeAtraso(p.Estado, p.FechaPrometida, DateTime.Today),
                Nota = nota,
                Items = reclamo ? p.Items.Where(i => i.Recibido < i.Cantidad).ToList() : p.Items,
                Adjunto = reclamo ? null : ArmarPdf(p),
            };
        }

        /// <summary>Vuelve a borrador una emisión cuyo correo no salió, sólo si nadie cambió la orden mientras tanto. Devuelve si volvió.</summary>
        private static async Task<bool> RevertirEmisionAsync(int ordenId, int version)
        {
            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync();
            var (orden, _) = await BloquearAsync(db, ordenId, version, CancellationToken.None);
            if (orden == null || orden.RevertirEmision() != null) return false;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return true;
        }

        /// <summary>
        /// Registra una entrega del proveedor en una única transacción:
        /// 1) guarda la recepción con su remito y, por ítem, la cantidad y el costo,
        /// 2) suma stock con su movimiento de historial,
        /// 3) opcionalmente actualiza el último costo del libro y el precio pactado con el proveedor,
        /// 4) deja la orden Recibida, o Recibida parcialmente si todavía falta algo.
        /// </summary>
        public async Task<ResultadoOperacion> RecibirAsync(RecepcionOrdenSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoRecibir);
            string usuario = UsuarioDeSesion();
            string? remito = string.IsNullOrWhiteSpace(s.Remito) ? null : s.Remito.Trim();
            if (Validar(s, remito) is string error) return ResultadoOperacion.Error(error);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);   // si se sale sin Commit, no queda nada

            var (orden, rechazo) = await BloquearAsync(db, s.OrdenId, s.Version, ct);
            if (orden == null) return rechazo!;

            var llega = s.Lineas.ToDictionary(l => l.DetalleId);
            if (llega.Keys.Except(orden.OR_Detalles.Select(d => d.DOR_ID)).Any())
                return ResultadoOperacion.Error("Uno o más libros no pertenecen a esta orden.");

            var yaRecibido = await db.DetallesRecepcion.Where(d => d.DRE_Recepcion.OR_ID == orden.OR_ID && !d.DRE_Recepcion.REC_Anulada)
                .GroupBy(d => d.DOR_ID)
                .Select(g => new { g.Key, Unidades = g.Sum(d => d.DRE_Cantidad) })
                .ToDictionaryAsync(x => x.Key, x => x.Unidades, ct);
            // Un ítem que la solicitud no trae no llegó en esta entrega.
            int Total(DetalleOrdenReposicion d) =>
                yaRecibido.GetValueOrDefault(d.DOR_ID) + (llega.TryGetValue(d.DOR_ID, out var l) ? l.CantidadRecibida : 0);
            int faltan = orden.OR_Detalles.Sum(d => DetalleOrdenReposicion.Pendiente(d.DOR_CantidadPedida, Total(d)));

            var ahora = DateTime.Now;
            if (orden.Recibir(ahora, usuario, quedaPendiente: faltan > 0) is string motivo) return ResultadoOperacion.Error(motivo);

            var recepcion = new RecepcionOrden { OR_ID = orden.OR_ID, REC_Fecha = ahora, REC_Usuario = usuario, REC_Remito = remito };
            db.RecepcionesOrden.Add(recepcion);

            var ids = orden.OR_Detalles.Select(d => d.LIB_ID).ToList();
            await db.Libros.Where(l => ids.Contains(l.LIB_ID)).LoadAsync(ct);
            string referencia = OrdenReposicion.FormatearNumero(orden.OR_ID);

            // Siempre en el mismo orden de libros: dos recepciones simultáneas no se bloquean entre sí.
            foreach (var detalle in orden.OR_Detalles.OrderBy(d => d.LIB_ID))
            {
                if (!llega.TryGetValue(detalle.DOR_ID, out var linea) || linea.CantidadRecibida == 0) continue;
                decimal costo = Math.Round(linea.CostoRecibido, 2);
                var renglon = new DetalleRecepcion { DOR_ID = detalle.DOR_ID, DRE_Cantidad = linea.CantidadRecibida, DRE_Costo = costo };
                recepcion.REC_Detalles.Add(renglon);

                var mov = await RegistroStock.AplicarAsync(db, detalle.LIB_ID, linea.CantidadRecibida, TipoMovimientoStock.RecepcionOrden,
                    usuario, motivo: "Recepción de mercadería",
                    observacion: Total(detalle) != detalle.DOR_CantidadPedida ? $"Pedido {detalle.DOR_CantidadPedida}, recibido {Total(detalle)} en total" : null,
                    referencia: referencia, ct: ct);
                if (mov != null) db.MovimientosStock.Add(mov);

                if (!s.ActualizarCostos) continue;
                if (detalle.DOR_Libro.LIB_PrecioCosto != costo)
                    (renglon.DRE_CostoAnterior, renglon.DRE_PrecioAnterior) = (detalle.DOR_Libro.LIB_PrecioCosto, detalle.DOR_Libro.LIB_PrecioVenta);
                await ActualizarCostoAsync(db, detalle.DOR_Libro, orden.OR_PROV_ID, costo, referencia, ct);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            string ingreso = $"Ingresaron {s.Lineas.Sum(l => l.CantidadRecibida)} unidad(es) al stock.";
            return ResultadoOperacion.Ok(orden.OR_ID, faltan > 0
                ? $"{ingreso} La orden queda abierta: faltan {faltan} unidad(es)."
                : $"{ingreso} La orden quedó recibida.",
                recepcion.REC_Detalles.Any(d => d.DRE_CostoAnterior != null) ? recepcion.REC_ID : null);
        }

        /// <summary>
        /// Deshace una entrega mal cargada en una única transacción: la marca como anulada, saca del stock lo que había
        /// ingresado y recalcula la orden con las entregas que quedan, aunque se hubiera cerrado con faltante.
        /// Los costos no se revierten, porque pudieron cambiar después.
        /// </summary>
        public async Task<ResultadoOperacion> AnularRecepcionAsync(int ordenId, int recepcionId, int version, string motivo,
            CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoAnularRecepcion);
            string usuario = UsuarioDeSesion();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);   // si se sale sin Commit, no queda nada

            var (orden, rechazo) = await BloquearAsync(db, ordenId, version, ct);
            if (orden == null) return rechazo!;

            var recepciones = await db.RecepcionesOrden.Include(r => r.REC_Detalles).Where(r => r.OR_ID == ordenId).ToListAsync(ct);
            var recepcion = recepciones.FirstOrDefault(r => r.REC_ID == recepcionId);
            if (recepcion == null) return ResultadoOperacion.Error("La entrega no pertenece a esta orden.");
            if (await DevolucionProveedorService.ImpedimentoParaAnularAsync(db, recepcionId, ct) is string devuelta) return ResultadoOperacion.Error(devuelta);
            if (await FacturaProveedorService.ImpedimentoParaAnularAsync(db, recepcionId, ct) is string facturada) return ResultadoOperacion.Error(facturada);
            if (recepcion.Anular(DateTime.Now, usuario, motivo) is string invalida) return ResultadoOperacion.Error(invalida);

            var vigentes = recepciones.Where(r => !r.REC_Anulada).ToList();
            var recibido = vigentes.SelectMany(r => r.REC_Detalles).ToLookup(d => d.DOR_ID, d => d.DRE_Cantidad);
            bool falta = orden.OR_Detalles.Any(d => DetalleOrdenReposicion.Pendiente(d.DOR_CantidadPedida, recibido[d.DOR_ID].Sum()) > 0);
            var ultima = vigentes.OrderBy(r => r.REC_Fecha).ThenBy(r => r.REC_ID).LastOrDefault();
            if (orden.AnularEntrega(ultima, falta) is string impedimento) return ResultadoOperacion.Error(impedimento);

            // Mismo orden de libros que las recepciones y las ventas: no se bloquean entre sí.
            var salidas = recepcion.REC_Detalles
                .GroupBy(d => orden.OR_Detalles.Single(i => i.DOR_ID == d.DOR_ID).LIB_ID)
                .Select(g => (LibroId: g.Key, Unidades: g.Sum(d => d.DRE_Cantidad)))
                .OrderBy(s => s.LibroId).ToList();
            var noAlcanzan = new List<string>();
            foreach (var (libroId, unidades) in salidas)
            {
                var mov = await RegistroStock.AplicarAsync(db, libroId, -unidades, TipoMovimientoStock.AnulacionRecepcion, usuario,
                    motivo: "Anulación de recepción", observacion: recepcion.REC_MotivoAnulacion,
                    referencia: OrdenReposicion.FormatearNumero(ordenId), ct: ct);
                if (mov != null)
                {
                    db.MovimientosStock.Add(mov);
                    continue;
                }
                var libro = await db.Libros.Where(l => l.LIB_ID == libroId).Select(l => new { l.LIB_Titulo, l.LIB_Stock }).SingleAsync(ct);
                noAlcanzan.Add($"• {libro.LIB_Titulo}: hay {libro.LIB_Stock} y hacen falta {unidades}.");
            }
            if (noAlcanzan.Count > 0)
                return ResultadoOperacion.Error("No se puede anular la entrega: parte de esa mercadería ya no está en stock " +
                    $"(se vendió o se ajustó).\n\n{string.Join("\n", noAlcanzan)}");

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(ordenId, $"Se anuló la entrega: salieron {salidas.Sum(s => s.Unidades)} unidad(es) del stock. " +
                $"La orden queda {orden.Estado.Descripcion.ToLower()}.");
        }

        private static string? Validar(RecepcionOrdenSolicitud s, string? remito)
        {
            if (s.Lineas.Any(l => l.CantidadRecibida < 0 || l.CostoRecibido < 0))
                return "Las cantidades y costos recibidos no pueden ser negativos.";
            if (s.Lineas.Sum(l => l.CantidadRecibida) <= 0)
                return "No se recibió ninguna unidad.";
            if (s.Lineas.Select(l => l.DetalleId).Distinct().Count() != s.Lineas.Count)
                return "Hay un libro repetido en la recepción.";
            if (remito?.Length > RecepcionOrden.MaximoRemito)
                return $"El número de remito no puede superar los {RecepcionOrden.MaximoRemito} caracteres.";
            return null;
        }

        /// <summary>Actualiza el último costo del libro y el precio pactado con el proveedor (o crea la asociación), con su trazabilidad.</summary>
        private static async Task ActualizarCostoAsync(Libreria db, Libro libro, int proveedorId, decimal costo, string? referencia, CancellationToken ct)
        {
            var proveedores = await db.ProveedoresLibros.Where(pl => pl.LIB_ID == libro.LIB_ID).ToListAsync(ct);
            var asociacion = proveedores.Find(pl => pl.PROV_ID == proveedorId);
            if (libro.LIB_PrecioCosto == costo && asociacion?.PL_PrecioCompra == costo) return;

            async Task<Dictionary<string, string?>> ValoresAsync() => new()
            {
                ["Precio de costo"] = AuditoriaLibros.Moneda(libro.LIB_PrecioCosto),
                ["Proveedores"] = await AuditoriaLibros.DescribirProveedoresAsync(db, proveedores.Select(p => (p.PROV_ID, p.PL_PrecioCompra, p.PL_Habitual)), ct),
            };

            var antes = await ValoresAsync();
            libro.LIB_PrecioCosto = costo;
            if (asociacion == null)
            {
                asociacion = new ProveedorLibro { PROV_ID = proveedorId, LIB_ID = libro.LIB_ID };
                db.ProveedoresLibros.Add(asociacion);
                proveedores.Add(asociacion);
            }
            asociacion.PL_PrecioCompra = costo;
            AuditoriaLibros.Registrar(db, libro, AuditoriaLibros.Comparar(antes, await ValoresAsync(),
                OperacionAuditoriaLibro.RecepcionOrden, AuditoriaLibros.UsuarioActual, DateTime.Now, referencia));
        }

        public Task<ResultadoOperacion> CancelarAsync(int ordenId, int version, string motivo, CancellationToken ct = default) =>
            AplicarAsync(PermisoCancelar, ordenId, version, (orden, usuario) => orden.Cancelar(DateTime.Now, usuario, motivo), "Orden cancelada.", ct);

        /// <summary>Da por terminada una orden recibida en parte: lo que falta ya no va a llegar. No mueve stock.</summary>
        public Task<ResultadoOperacion> CerrarConFaltanteAsync(int ordenId, int version, string motivo, CancellationToken ct = default) =>
            AplicarAsync(PermisoCancelar, ordenId, version, (orden, usuario) => orden.CerrarConFaltante(DateTime.Now, usuario, motivo),
                "Orden cerrada con faltante.", ct);

        /// <summary>Reprograma la entrega (con motivo) o carga la fecha por primera vez.</summary>
        public Task<ResultadoOperacion> CambiarFechaPrometidaAsync(int ordenId, int version, DateTime fecha, string? motivo,
            CancellationToken ct = default) =>
            AplicarAsync(PermisoGenerar, ordenId, version, (orden, usuario) => orden.CambiarFechaPrometida(fecha, DateTime.Now, usuario, motivo),
                $"Entrega prometida para el {fecha:dd/MM/yyyy}.", ct);

        /// <summary>Cambio que sólo toca la cabecera de la orden: no mueve stock ni manda correos.</summary>
        private static async Task<ResultadoOperacion> AplicarAsync(string permiso, int ordenId, int version,
            Func<OrdenReposicion, string, string?> transicion, string mensaje, CancellationToken ct)
        {
            PermisoService.Instancia.Exigir(permiso);
            string usuario = UsuarioDeSesion();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var (orden, rechazo) = await BloquearAsync(db, ordenId, version, ct);
            if (orden == null) return rechazo!;
            if (transicion(orden, usuario) is string impedimento) return ResultadoOperacion.Error(impedimento);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(ordenId, mensaje);
        }

        #endregion
    }
}
