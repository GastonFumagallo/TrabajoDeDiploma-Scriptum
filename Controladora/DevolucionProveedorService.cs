using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;

namespace Controladora
{
    /// <summary>
    /// Devoluciones de mercadería a un proveedor. Salen de lo que entregó: los libros dejan el stock y la devolución queda
    /// pendiente hasta que se carga si la repuso, la acreditó o la rechazó. También se puede anular mientras está pendiente.
    ///
    /// Registrar bloquea las órdenes de origen y después los libros, siempre en el mismo orden: no se cruza con otra
    /// devolución, con la anulación de una entrega ni con las ventas.
    /// </summary>
    public sealed class DevolucionProveedorService
    {
        private static readonly Lazy<DevolucionProveedorService> instancia = new(() => new DevolucionProveedorService());
        public static DevolucionProveedorService Instancia => instancia.Value;
        private DevolucionProveedorService() { }

        public const string Permiso = "DevolverProveedor";
        private const string YaNoSePuede = "Uno de los libros ya no se puede devolver. Vuelva a elegirlos.";

        /// <summary>Renglones entregados por el proveedor que no se devolvieron enteros, la entrega más nueva primero.</summary>
        /// <param name="recepcionId">Una entrega puntual, o null para todas.</param>
        public async Task<List<RecibidoParaDevolverDTO>> ObtenerRecibidosAsync(int proveedorId, int? recepcionId = null, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var renglones = db.DetallesRecepcion.AsNoTracking().Where(d => d.DRE_Recepcion.REC_Orden.OR_PROV_ID == proveedorId);
            if (recepcionId is int id) renglones = renglones.Where(d => d.REC_ID == id);
            return await LeerRecibidosAsync(renglones, ct);
        }

        private static async Task<List<RecibidoParaDevolverDTO>> LeerRecibidosAsync(IQueryable<DetalleRecepcion> renglones, CancellationToken ct)
        {
            var filas = await renglones
                .Where(d => !d.DRE_Recepcion.REC_Anulada)
                .OrderByDescending(d => d.DRE_Recepcion.REC_Fecha).ThenBy(d => d.DRE_Item.DOR_Libro.LIB_Titulo).ThenBy(d => d.DRE_ID)
                .Select(d => new RecibidoParaDevolverDTO
                {
                    RenglonId = d.DRE_ID,
                    RecepcionId = d.REC_ID,
                    OrdenId = d.DRE_Recepcion.OR_ID,
                    LibroId = d.DRE_Item.LIB_ID,
                    Titulo = d.DRE_Item.DOR_Libro.LIB_Titulo,
                    Fecha = d.DRE_Recepcion.REC_Fecha,
                    Remito = d.DRE_Recepcion.REC_Remito,
                    Recibidas = d.DRE_Cantidad,
                    YaDevueltas = d.DRE_Devoluciones.Where(v => !v.DDP_Devolucion.DPR_Reingreso).Sum(v => (int?)v.DDP_Cantidad) ?? 0,
                    Stock = d.DRE_Item.DOR_Libro.LIB_Stock,
                    Costo = d.DRE_Costo,
                })
                .ToListAsync(ct);
            return filas.Where(f => f.YaDevueltas < f.Recibidas).ToList();
        }

        /// <param name="estado">Uno de <see cref="EstadoDevolucionProveedor"/>, o null para todas.</param>
        public async Task<List<DevolucionProveedorDTO>> ObtenerAsync(string? estado = null, int? proveedorId = null, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var query = db.DevolucionesProveedor.AsNoTracking();
            if (estado != null) query = query.Where(d => d.DPR_Estado == estado);
            if (proveedorId is int proveedor) query = query.Where(d => d.PROV_ID == proveedor);
            return await Proyectar(query.OrderByDescending(d => d.DPR_ID)).ToListAsync(ct);
        }

        /// <summary>Cuántas esperan respuesta del proveedor.</summary>
        public async Task<int> ContarPendientesAsync(CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.DevolucionesProveedor.CountAsync(d => d.DPR_Estado == EstadoDevolucionProveedor.Pendiente, ct);
        }

        private static IQueryable<DevolucionProveedorDTO> Proyectar(IQueryable<DevolucionProveedor> query) => query.Select(d => new DevolucionProveedorDTO
        {
            DevolucionId = d.DPR_ID,
            Fecha = d.DPR_Fecha,
            Proveedor = d.DPR_Proveedor.PROV_Empresa != "" ? d.DPR_Proveedor.PROV_Empresa : d.DPR_Proveedor.PER_Proveedor.PER_Nombre,
            Cuit = d.DPR_Proveedor.PROV_CUIT,
            Usuario = d.DPR_Usuario,
            MotivoCodigo = d.DPR_Motivo,
            Observaciones = d.DPR_Observaciones,
            EstadoCodigo = d.DPR_Estado,
            FechaCierre = d.DPR_FechaCierre,
            UsuarioCierre = d.DPR_UsuarioCierre,
            MotivoCierre = d.DPR_MotivoCierre,
            NotaCredito = d.DPR_NotaCredito,
            ImporteAcreditado = d.DPR_ImporteAcreditado,
            Reingreso = d.DPR_Reingreso,
            Lineas = d.DPR_Detalles.OrderBy(l => l.DDP_Recibido.DRE_Item.DOR_Libro.LIB_Titulo).ThenBy(l => l.DDP_ID).Select(l => new LineaDevolucionProveedorDTO
            {
                Titulo = l.DDP_Recibido.DRE_Item.DOR_Libro.LIB_Titulo,
                Codigo = l.DDP_Recibido.DRE_Item.DOR_Libro.LIB_ISBN,
                OrdenId = l.DDP_Recibido.DRE_Recepcion.OR_ID,
                FechaEntrega = l.DDP_Recibido.DRE_Recepcion.REC_Fecha,
                Remito = l.DDP_Recibido.DRE_Recepcion.REC_Remito,
                Cantidad = l.DDP_Cantidad,
                Costo = l.DDP_Recibido.DRE_Costo,
            }).ToList(),
        });

        /// <summary>Comprobante para entregarle al proveedor con los libros, o null si la devolución no existe.</summary>
        public async Task<(string NombreArchivo, byte[] Contenido)?> GenerarPdfAsync(int devolucionId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var d = await Proyectar(db.DevolucionesProveedor.AsNoTracking().Where(x => x.DPR_ID == devolucionId)).FirstOrDefaultAsync(ct);
            return d == null ? null : ($"{d.Numero}.pdf", DevolucionProveedorPdf.Crear(d));
        }

        /// <summary>Registra la devolución y saca los libros del stock, todo o nada.</summary>
        public async Task<ResultadoOperacion> RegistrarAsync(DevolucionProveedorSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();
            string? observaciones = string.IsNullOrWhiteSpace(s.Observaciones) ? null : s.Observaciones.Trim();
            if (Validar(s, observaciones) is string error) return ResultadoOperacion.Error(error);
            var pedido = s.Lineas.Where(l => l.Cantidad > 0).ToDictionary(l => l.RenglonId, l => l.Cantidad);
            var ids = pedido.Keys.ToList();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);   // si se sale sin Commit, no queda nada

            // Primero las órdenes, como al anular una entrega. Recién con ellas bloqueadas se lee cuánto queda por devolver.
            var ordenes = await db.DetallesRecepcion.Where(d => ids.Contains(d.DRE_ID)).Select(d => d.DRE_Recepcion.OR_ID).Distinct().OrderBy(id => id).ToListAsync(ct);
            foreach (int ordenId in ordenes)
                await db.OrdenesReposicion.FromSqlInterpolated($"SELECT * FROM OrdenesReposicion WITH (UPDLOCK, ROWLOCK) WHERE OR_ID = {ordenId}")
                    .AsNoTracking().LoadAsync(ct);

            var recibidos = await LeerRecibidosAsync(db.DetallesRecepcion.AsNoTracking()
                .Where(d => ids.Contains(d.DRE_ID) && d.DRE_Recepcion.REC_Orden.OR_PROV_ID == s.ProveedorId), ct);
            if (recibidos.Count != ids.Count) return ResultadoOperacion.Error(YaNoSePuede);
            foreach (var r in recibidos)
                if (pedido[r.RenglonId] > r.Recibidas - r.YaDevueltas)
                    return ResultadoOperacion.Error($"De \"{r.Titulo}\" se puede devolver {r.Recibidas - r.YaDevueltas} de la entrega {r.Entrega}.");

            var devolucion = new DevolucionProveedor
            {
                PROV_ID = s.ProveedorId,
                DPR_Fecha = DateTime.Now,
                DPR_Usuario = usuario,
                DPR_Motivo = s.Motivo,
                DPR_Observaciones = observaciones,
                DPR_Detalles = ids.Order().Select(id => new DetalleDevolucionProveedor { DRE_ID = id, DDP_Cantidad = pedido[id] }).ToList(),
            };
            db.DevolucionesProveedor.Add(devolucion);
            await db.SaveChangesAsync(ct);   // recién acá se conoce el número

            var noAlcanzan = new List<string>();
            foreach (var libro in recibidos.GroupBy(r => (r.LibroId, r.Titulo)).OrderBy(g => g.Key.LibroId))
            {
                int unidades = libro.Sum(r => pedido[r.RenglonId]);
                var mov = await RegistroStock.AplicarAsync(db, libro.Key.LibroId, -unidades, TipoMovimientoStock.DevolucionProveedor, usuario,
                    motivo: MotivoDevolucionProveedor.Descripcion(s.Motivo), observacion: observaciones,
                    referencia: DevolucionProveedor.FormatearNumero(devolucion.DPR_ID), ct: ct);
                if (mov != null) db.MovimientosStock.Add(mov);
                else
                {
                    int hay = await db.Libros.Where(l => l.LIB_ID == libro.Key.LibroId).Select(l => l.LIB_Stock).SingleAsync(ct);
                    noAlcanzan.Add($"• {libro.Key.Titulo}: hay {hay} y se quieren devolver {unidades}.");
                }
            }
            if (noAlcanzan.Count > 0) return ResultadoOperacion.Error("No alcanza el stock para devolver:\n\n" + string.Join("\n", noAlcanzan));

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(devolucion.DPR_ID,
                $"Se registró la devolución {DevolucionProveedor.FormatearNumero(devolucion.DPR_ID)}: salieron {pedido.Values.Sum()} unidad(es) del stock.");
        }

        private static string? Validar(DevolucionProveedorSolicitud s, string? observaciones)
        {
            if (s.Lineas.Any(l => l.Cantidad < 0)) return "Las cantidades no pueden ser negativas.";
            if (s.Lineas.All(l => l.Cantidad == 0)) return "Indique cuántos libros se devuelven.";
            if (s.Lineas.Select(l => l.RenglonId).Distinct().Count() != s.Lineas.Count) return "Hay un renglón repetido en la devolución.";
            if (!MotivoDevolucionProveedor.Todos.Contains(s.Motivo)) return "Elija el motivo de la devolución.";
            if (observaciones?.Length > DevolucionProveedor.MaximoObservaciones)
                return $"Las observaciones no pueden superar los {DevolucionProveedor.MaximoObservaciones} caracteres.";
            return null;
        }

        /// <summary>El proveedor mandó otros ejemplares: vuelven al stock.</summary>
        public Task<ResultadoOperacion> ReponerAsync(int devolucionId, CancellationToken ct = default) =>
            CerrarAsync(devolucionId, (d, usuario) => d.Reponer(DateTime.Now, usuario), "Repuesta por el proveedor", ct);

        /// <summary>El proveedor la descontó con una nota de crédito. El stock no cambia.</summary>
        public Task<ResultadoOperacion> AcreditarAsync(int devolucionId, string? notaCredito, decimal importe, CancellationToken ct = default) =>
            CerrarAsync(devolucionId, (d, usuario) => d.Acreditar(DateTime.Now, usuario, notaCredito, importe), "Acreditada por el proveedor", ct);

        /// <summary>El proveedor no la aceptó.</summary>
        /// <param name="vuelvenAlStock">false si los libros no se pueden vender.</param>
        public Task<ResultadoOperacion> RechazarAsync(int devolucionId, string? motivo, bool vuelvenAlStock, CancellationToken ct = default) =>
            CerrarAsync(devolucionId, (d, usuario) => d.Rechazar(DateTime.Now, usuario, motivo, vuelvenAlStock), "Rechazada por el proveedor", ct);

        /// <summary>Se cargó mal: los libros vuelven al stock y no cuenta en los reportes.</summary>
        public Task<ResultadoOperacion> AnularAsync(int devolucionId, string? motivo, CancellationToken ct = default) =>
            CerrarAsync(devolucionId, (d, usuario) => d.Anular(DateTime.Now, usuario, motivo), "Devolución anulada", ct);

        /// <summary>Termina una devolución pendiente y, si corresponde, devuelve los libros al stock.</summary>
        private static async Task<ResultadoOperacion> CerrarAsync(int devolucionId, Func<DevolucionProveedor, string, string?> cerrar, string motivo,
            CancellationToken ct)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var devolucion = await db.DevolucionesProveedor
                .FromSqlInterpolated($"SELECT * FROM DevolucionesProveedor WITH (UPDLOCK, ROWLOCK) WHERE DPR_ID = {devolucionId}")
                .FirstOrDefaultAsync(ct);
            if (devolucion == null) return ResultadoOperacion.Error("La devolución ya no existe.");
            if (cerrar(devolucion, usuario) is string impedimento) return ResultadoOperacion.Error(impedimento);

            if (devolucion.DPR_Estado == EstadoDevolucionProveedor.Acreditada)
                db.NotasCreditoProveedor.Add(new NotaCreditoProveedor
                {
                    PROV_ID = devolucion.PROV_ID, DPR_ID = devolucionId, NCP_Numero = devolucion.DPR_NotaCredito!, NCP_Importe = devolucion.DPR_ImporteAcreditado!.Value,
                    NCP_Fecha = DateTime.Today, NCP_FechaRegistro = DateTime.Now, NCP_Usuario = usuario,
                });

            string numero = DevolucionProveedor.FormatearNumero(devolucionId);
            int vuelven = 0;
            if (devolucion.DPR_Reingreso)
            {
                var libros = await db.DetallesDevolucionProveedor.Where(d => d.DPR_ID == devolucionId)
                    .GroupBy(d => d.DDP_Recibido.DRE_Item.LIB_ID)
                    .Select(g => new { LibroId = g.Key, Unidades = g.Sum(d => d.DDP_Cantidad) })
                    .OrderBy(x => x.LibroId).ToListAsync(ct);
                foreach (var l in libros)
                {
                    var mov = await RegistroStock.AplicarAsync(db, l.LibroId, l.Unidades, TipoMovimientoStock.ReingresoProveedor, usuario,
                        motivo: motivo, observacion: devolucion.DPR_MotivoCierre, referencia: numero, ct: ct);
                    if (mov != null) db.MovimientosStock.Add(mov);
                }
                vuelven = libros.Sum(l => l.Unidades);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(devolucionId, $"La devolución {numero} quedó {EstadoDevolucionProveedor.Descripcion(devolucion.DPR_Estado).ToLower()}. " +
                (vuelven > 0 ? $"Volvieron {vuelven} unidad(es) al stock." : "El stock no cambió."));
        }

        /// <summary>Por qué no se puede anular una entrega, si tiene devoluciones; o null. La orden tiene que estar bloqueada.</summary>
        internal static async Task<string?> ImpedimentoParaAnularAsync(Libreria db, int recepcionId, CancellationToken ct)
        {
            var devoluciones = await db.DevolucionesProveedor
                .Where(d => d.DPR_Estado != EstadoDevolucionProveedor.Anulada && d.DPR_Detalles.Any(l => l.DDP_Recibido.REC_ID == recepcionId))
                .OrderBy(d => d.DPR_ID).Select(d => new { d.DPR_ID, d.DPR_Estado }).ToListAsync(ct);
            if (devoluciones.Count == 0) return null;
            // Si alguna ya tiene respuesta se nombra ésa: esas no se anulan, y no hay nada que hacer.
            var terminada = devoluciones.FirstOrDefault(d => d.DPR_Estado != EstadoDevolucionProveedor.Pendiente);
            const string inicio = "No se puede anular la entrega: tiene libros devueltos al proveedor en ";
            return terminada != null
                ? $"{inicio}{DevolucionProveedor.FormatearNumero(terminada.DPR_ID)}, que ya tiene respuesta."
                : $"{inicio}{string.Join(", ", devoluciones.Select(d => DevolucionProveedor.FormatearNumero(d.DPR_ID)))}. Antes hay que anular la devolución.";
        }

        private static string UsuarioDeSesion() =>
            Sesion.Instancia.Usuario?.USU_Nombre ?? throw new AccesoDenegadoException("sesión iniciada");
    }
}
