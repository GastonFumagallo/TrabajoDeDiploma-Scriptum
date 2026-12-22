using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;

namespace Controladora
{
    /// <summary>Lo que la pantalla necesita para armar una devolución, o el motivo por el que no se puede.</summary>
    public sealed class DevolucionPreparadaDTO
    {
        public int VentaId { get; init; }
        public string Comprobante => Venta.FormatearComprobante(VentaId);
        public int ClienteId { get; init; }
        public string Cliente { get; init; } = "";
        public DateTime Fecha { get; init; }
        public string MedioPago { get; init; } = "";
        /// <summary>Uno, o dos si el pago fue combinado, en el orden en que se cargaron.</summary>
        public IReadOnlyList<PagoDevolvibleDTO> Pagos { get; init; } = Array.Empty<PagoDevolvibleDTO>();
        /// <summary>Caja abierta, de la que saldría el efectivo.</summary>
        public int? CajaId { get; init; }
        public IReadOnlyList<LineaDevolvibleDTO> Lineas { get; init; } = Array.Empty<LineaDevolvibleDTO>();
        public VentaCobrada Cobrado { get; init; } = new(0m, 0m, 0m);
        public DevueltoPrevio Previo { get; init; } = DevueltoPrevio.Nada;
        public string? Impedimento { get; init; }
    }

    /// <summary>
    /// Devolución de parte de una venta. Reintegra lo que se pagó (<see cref="CalculadoraDevolucion"/>), repone los
    /// libros sanos y deja un comprobante propio con su fecha y su caja; la venta y las cajas cerradas no cambian.
    /// Bloquea siempre en el mismo orden que las ventas: caja, venta, libros.
    /// </summary>
    public sealed class DevolucionesService
    {
        public const string Permiso = "RegistrarDevolucion";
        public const string PermisoVerDetalles = "VerDetalles";
        public const int LargoMotivoMinimo = 5, LargoMotivo = 250;

        private static readonly Lazy<DevolucionesService> instancia = new(() => new DevolucionesService());

        /// <summary>Singleton perezoso, igual que <see cref="CajaService.Instancia"/>.</summary>
        public static DevolucionesService Instancia => instancia.Value;

        private DevolucionesService() { }

        public async Task<DevolucionPreparadaDTO> PrepararAsync(int ventaId, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            await using var db = new Libreria();
            var cajaId = await db.Cajas.Where(c => c.CAJ_Estado == EstadoCaja.Abierta).Select(c => (int?)c.CAJ_ID).FirstOrDefaultAsync(ct);
            return (await LeerAsync(db, ventaId, cajaId, ct)).Datos;
        }

        /// <summary>Lo que se reintegraría. La pantalla lo recalcula con cada cambio, sin ir a la base.</summary>
        public CalculoDevolucion Calcular(DevolucionPreparadaDTO datos, IEnumerable<ItemDevolucion> items)
        {
            var precios = datos.Lineas.ToDictionary(l => l.DetalleId, l => l.PrecioUnitario);
            return CalculadoraDevolucion.Calcular(datos.Cobrado, datos.Previo,
                items.Select(i => new LineaADevolver(i.DetalleId, precios[i.DetalleId], i.Cantidad)));
        }

        /// <summary>Cuánto se devuelve por cada medio (<see cref="CalculadoraDevolucion.Repartir"/>), sin los que dan cero.</summary>
        public IReadOnlyList<ReintegroDTO> Repartir(DevolucionPreparadaDTO datos, decimal total)
        {
            var reparto = CalculadoraDevolucion.Repartir(
                datos.Pagos.Select(p => new PagoCobrado(p.PagoId, p.Monto, p.Reintegrado)).ToList(), total);
            return datos.Pagos.Where(p => reparto[p.PagoId] > 0)
                .Select(p => new ReintegroDTO(p.PagoId, p.Medio, p.EsEfectivo, reparto[p.PagoId], p.EsCuentaCorriente)).ToList();
        }

        /// <summary>
        /// Registra la devolución en una única transacción. Con la caja y la venta bloqueadas vuelve a controlar todo:
        /// lo que mostró la pantalla pudo cambiar en otro puesto.
        /// </summary>
        public async Task<ResultadoDevolucion> RegistrarAsync(SolicitudDevolucion s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();
            string motivo = ValidarMotivo(s.Motivo);
            ValidarItems(s.Items);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var caja = await CajaService.BloquearCajaAbiertaAsync(db, ct);
            if (caja?.CAJ_ID != s.CajaId)
                throw new ReglaNegocioException($"La caja #{s.CajaId} ya no está abierta. Actualizá la pantalla.");
            await BloquearVentaAsync(db, s.VentaId, ct);

            var (datos, libros) = await LeerAsync(db, s.VentaId, caja!.CAJ_ID, ct);
            if (datos.Impedimento != null)
                throw new ReglaNegocioException(datos.Impedimento);

            var lineas = datos.Lineas.ToDictionary(l => l.DetalleId);
            if (s.Items.Any(i => !lineas.ContainsKey(i.DetalleId)))
                throw new ValidacionException("Items", "Uno de los libros no pertenece a la venta.");
            foreach (var item in s.Items)
                if (item.Cantidad > lineas[item.DetalleId].Pendientes)
                    throw new ReglaNegocioException(
                        $"De '{lineas[item.DetalleId].Libro}' se pueden devolver {lineas[item.DetalleId].Pendientes} como máximo.");

            var calculo = Calcular(datos, s.Items);
            if (calculo.Total != s.TotalEsperado)
                throw new ReglaNegocioException($"El importe a devolver cambió: ahora es {calculo.Total:C2}. Revisalo antes de registrar.");
            var reintegros = Repartir(datos, calculo.Total);
            decimal efectivo = reintegros.Where(r => r.EsEfectivo).Sum(r => r.Monto);
            if (efectivo > 0)
            {
                var disponible = await CajaService.EfectivoDisponibleAsync(db, caja, ct);
                if (efectivo > disponible)
                    throw new ReglaNegocioException($"En la caja hay {disponible:C2}. No alcanza para devolver {efectivo:C2}.");
            }

            var devolucion = new Devolucion
            {
                VEN_ID = s.VentaId,
                CAJ_ID = caja.CAJ_ID,
                DEV_Fecha = DateTime.Now,
                DEV_Usuario = usuario,
                DEV_Motivo = motivo,
                DEV_Subtotal = calculo.Subtotal,
                DEV_Total = calculo.Total,
                DEV_IVA = calculo.IVA,
                DEV_Detalles = s.Items.OrderBy(i => i.DetalleId).Select(i => new DetalleDevolucion
                {
                    DV_ID = i.DetalleId,
                    DDV_Cantidad = i.Cantidad,
                    DDV_Danados = i.Danados,
                    DDV_Importe = calculo.Importes[i.DetalleId],
                }).ToList(),
                DEV_Reintegros = reintegros.Select(r => new ReintegroDevolucion { PAG_ID = r.PagoId, RDV_Monto = r.Monto }).ToList(),
            };
            db.Devoluciones.Add(devolucion);
            await db.SaveChangesAsync(ct);   // recién acá se conoce el número de comprobante

            await MoverStockAsync(db, s.Items.Select(i => (libros[i.DetalleId], i.Cantidad - i.Danados)),
                TipoMovimientoStock.Devolucion, "Devolución", motivo, usuario, devolucion.DEV_ID, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new ResultadoDevolucion(devolucion.DEV_ID, calculo.Total, reintegros, caja.CAJ_ID);
        }

        /// <summary>
        /// Anula una devolución mal cargada: vuelve a descontar los libros repuestos y el efectivo queda en la caja.
        /// Sólo con su caja abierta, porque una caja cerrada no cambia.
        /// </summary>
        public async Task AnularAsync(int devolucionId, string motivo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();
            motivo = ValidarMotivo(motivo);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var caja = await CajaService.BloquearCajaAbiertaAsync(db, ct);
            int ventaId = await db.Devoluciones.Where(d => d.DEV_ID == devolucionId).Select(d => (int?)d.VEN_ID).FirstOrDefaultAsync(ct)
                ?? throw new ReglaNegocioException("La devolución no existe.");
            await BloquearVentaAsync(db, ventaId, ct);

            var devolucion = await db.Devoluciones.FirstAsync(d => d.DEV_ID == devolucionId, ct);
            if (devolucion.DEV_Anulada)
                throw new ReglaNegocioException("La devolución ya estaba anulada.");
            if (caja?.CAJ_ID != devolucion.CAJ_ID)
                throw new ReglaNegocioException("Sólo se puede anular una devolución mientras su caja siga abierta.");

            devolucion.DEV_Anulada = true;
            devolucion.DEV_FechaAnulacion = DateTime.Now;
            devolucion.DEV_MotivoAnulacion = motivo;
            devolucion.DEV_UsuarioAnulacion = usuario;

            var sanos = await db.DetallesDevolucion.Where(d => d.DEV_ID == devolucionId)
                .Select(d => new { d.DDV_DetalleVenta.LIB_ID, Cantidad = d.DDV_Cantidad - d.DDV_Danados }).ToListAsync(ct);
            await MoverStockAsync(db, sanos.Select(d => (d.LIB_ID, -d.Cantidad)),
                TipoMovimientoStock.AnulacionDevolucion, "Anulación de devolución", motivo, usuario, devolucionId, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        /// <summary>Todas las devoluciones de la venta, también las anuladas.</summary>
        public async Task<IReadOnlyList<DevolucionListadoDTO>> ListarAsync(int ventaId, CancellationToken ct = default)
        {
            ExigirVer();
            await using var db = new Libreria();
            var filas = await db.Devoluciones.AsNoTracking()
                .Where(d => d.VEN_ID == ventaId)
                .OrderBy(d => d.DEV_ID)
                .Select(d => new
                {
                    Devolucion = d,
                    CajaAbierta = d.DEV_Caja.CAJ_Estado == EstadoCaja.Abierta,
                    Libros = d.DEV_Detalles.OrderBy(x => x.DDV_ID)
                        .Select(x => new { x.DDV_DetalleVenta.DV_Libro.LIB_Titulo, x.DDV_Cantidad, x.DDV_Danados }).ToList(),
                })
                .ToListAsync(ct);

            return filas.Select(f => new DevolucionListadoDTO
            {
                Id = f.Devolucion.DEV_ID,
                Fecha = f.Devolucion.DEV_Fecha,
                Libros = string.Join(", ", f.Libros.Select(l => $"{l.DDV_Cantidad} × {l.LIB_Titulo}")),
                Unidades = f.Libros.Sum(l => l.DDV_Cantidad),
                Danados = f.Libros.Sum(l => l.DDV_Danados),
                Total = f.Devolucion.DEV_Total,
                Usuario = f.Devolucion.DEV_Usuario,
                Motivo = f.Devolucion.DEV_Motivo,
                Anulada = f.Devolucion.DEV_Anulada,
                MotivoAnulacion = f.Devolucion.DEV_MotivoAnulacion,
                PuedeAnularse = !f.Devolucion.DEV_Anulada && f.CajaAbierta,
            }).ToList();
        }

        /// <summary>Comprobante de la devolución, también si está anulada. null si no existe.</summary>
        public async Task<TicketDevolucionDTO?> GenerarTicketAsync(int devolucionId, CancellationToken ct = default)
        {
            ExigirVer();
            await using var db = new Libreria();
            return await db.Devoluciones.AsNoTracking()
                .Where(d => d.DEV_ID == devolucionId)
                .Select(d => new TicketDevolucionDTO
                {
                    Comprobante = Devolucion.FormatearComprobante(d.DEV_ID),
                    ComprobanteVenta = Venta.FormatearComprobante(d.VEN_ID),
                    Fecha = d.DEV_Fecha,
                    Cliente = d.DEV_Venta.VEN_Cliente.CLI_Persona.PER_Nombre,
                    MedioPago = string.Join(" + ", d.DEV_Venta.VEN_Pagos.OrderBy(p => p.PAG_ID).Select(p => p.PAG_MetodoPago.MP_Nombre).ToList()),
                    Reintegros = d.DEV_Reintegros.OrderBy(r => r.PAG_ID)
                        .Select(r => new ImporteMedioDTO(r.RDV_Pago.PAG_MetodoPago.MP_Nombre, r.RDV_Monto)).ToList(),
                    Usuario = d.DEV_Usuario,
                    Motivo = d.DEV_Motivo,
                    Anulada = d.DEV_Anulada,
                    FechaAnulacion = d.DEV_FechaAnulacion,
                    MotivoAnulacion = d.DEV_MotivoAnulacion,
                    Subtotal = d.DEV_Subtotal,
                    Ajuste = d.DEV_Total - d.DEV_Subtotal,
                    IVA = d.DEV_IVA,
                    Total = d.DEV_Total,
                    Detalles = d.DEV_Detalles.OrderBy(x => x.DDV_ID).Select(x => new DetalleTicketDTO
                    {
                        Libro = x.DDV_DetalleVenta.DV_Libro.LIB_Titulo,
                        Cantidad = x.DDV_Cantidad,
                        PrecioUnitario = x.DDV_DetalleVenta.DV_PrecioUnitario,
                        Subtotal = x.DDV_Cantidad * x.DDV_DetalleVenta.DV_PrecioUnitario,
                    }).ToList(),
                })
                .FirstOrDefaultAsync(ct);
        }

        /// <summary>Las ve quien puede ver el detalle de una venta o registrar devoluciones.</summary>
        private static void ExigirVer()
        {
            if (!PermisoService.Instancia.TienePermiso(PermisoVerDetalles))
                PermisoService.Instancia.Exigir(Permiso);
        }

        /// <summary>
        /// Bloquea la fila de la venta hasta el fin de la transacción. La usan la devolución y la anulación de ventas,
        /// después de la caja y antes de leer nada de la venta: así ninguna decide con datos que la otra está cambiando.
        /// </summary>
        internal static async Task BloquearVentaAsync(Libreria db, int ventaId, CancellationToken ct) =>
            await db.Database.SqlQuery<int>($"SELECT VEN_ID AS Value FROM Ventas WITH (UPDLOCK, ROWLOCK) WHERE VEN_ID = {ventaId}")
                .ToListAsync(ct);

        /// <summary>
        /// La venta con lo ya devuelto y la única evaluación de si se puede devolver: la usan la vista previa y el registro.
        /// Devuelve también el libro de cada detalle.
        /// </summary>
        private static async Task<(DevolucionPreparadaDTO Datos, Dictionary<int, int> Libros)> LeerAsync(
            Libreria db, int ventaId, int? cajaId, CancellationToken ct)
        {
            var venta = await db.Ventas.AsNoTracking()
                .Where(v => v.VEN_ID == ventaId)
                .Select(v => new
                {
                    v.CLI_ID, Cliente = v.VEN_Cliente.CLI_Persona.PER_Nombre, v.VEN_Fecha, v.VEN_Anulada,
                    v.VEN_Subtotal, v.VEN_Total, v.VEN_IVA,
                    Detalles = v.VEN_Detalles.OrderBy(d => d.DV_ID)
                        .Select(d => new { d.DV_ID, d.LIB_ID, d.DV_Libro.LIB_Titulo, d.DV_PrecioUnitario, d.DV_Cantidad }).ToList(),
                    Pagos = v.VEN_Pagos.OrderBy(p => p.PAG_ID)
                        .Select(p => new { p.PAG_ID, p.PAG_MetodoPago.MP_Nombre, p.PAG_MetodoPago.MP_Tipo, p.PAG_Monto }).ToList(),
                    Devoluciones = v.VEN_Devoluciones.Where(d => !d.DEV_Anulada)
                        .Select(d => new { d.DEV_Subtotal, d.DEV_Total, d.DEV_IVA }).ToList(),
                })
                .AsSplitQuery()
                .FirstOrDefaultAsync(ct)
                ?? throw new ReglaNegocioException("La venta no existe.");

            var devueltos = await db.DetallesDevolucion.AsNoTracking()
                .Where(d => d.DDV_Devolucion.VEN_ID == ventaId && !d.DDV_Devolucion.DEV_Anulada)
                .GroupBy(d => d.DV_ID)
                .Select(g => new { DetalleId = g.Key, Cantidad = g.Sum(d => d.DDV_Cantidad) })
                .ToDictionaryAsync(g => g.DetalleId, g => g.Cantidad, ct);

            var reintegrados = await db.ReintegrosDevolucion.AsNoTracking()
                .Where(r => r.RDV_Devolucion.VEN_ID == ventaId && !r.RDV_Devolucion.DEV_Anulada)
                .GroupBy(r => r.PAG_ID)
                .Select(g => new { PagoId = g.Key, Monto = g.Sum(r => r.RDV_Monto) })
                .ToDictionaryAsync(g => g.PagoId, g => g.Monto, ct);

            var lineas = venta.Detalles.Select(d => new LineaDevolvibleDTO(d.DV_ID, d.LIB_Titulo, d.DV_PrecioUnitario,
                d.DV_Cantidad, devueltos.GetValueOrDefault(d.DV_ID))).ToList();
            var vence = venta.VEN_Fecha.Date.AddDays(ConfiguracionVentas.DiasDevolucion);

            string? impedimento =
                venta.VEN_Anulada ? "La venta está anulada."
                : lineas.All(l => l.Pendientes <= 0) ? "La venta ya se devolvió completa."
                : DateTime.Today > vence ? $"El plazo para devolver esta venta venció el {vence:dd/MM/yyyy}."
                : cajaId == null ? "Para registrar una devolución hace falta una caja abierta."
                : null;

            var datos = new DevolucionPreparadaDTO
            {
                VentaId = ventaId,
                ClienteId = venta.CLI_ID,
                Cliente = venta.Cliente,
                Fecha = venta.VEN_Fecha,
                MedioPago = string.Join(" + ", venta.Pagos.Select(p => p.MP_Nombre)),
                Pagos = venta.Pagos.Select(p => new PagoDevolvibleDTO(p.PAG_ID, p.MP_Nombre, p.MP_Tipo == TipoMedioPago.Efectivo,
                    p.PAG_Monto, reintegrados.GetValueOrDefault(p.PAG_ID), p.MP_Tipo == TipoMedioPago.CuentaCorriente)).ToList(),
                CajaId = cajaId,
                Lineas = lineas,
                Cobrado = new(venta.VEN_Subtotal, venta.VEN_Total, venta.VEN_IVA),
                Previo = new(venta.Devoluciones.Sum(d => d.DEV_Subtotal), venta.Devoluciones.Sum(d => d.DEV_Total),
                    venta.Devoluciones.Sum(d => d.DEV_IVA)),
                Impedimento = impedimento,
            };
            return (datos, venta.Detalles.ToDictionary(d => d.DV_ID, d => d.LIB_ID));
        }

        /// <summary>Aplica los cambios de stock siempre en el mismo orden de libros, para no cruzarse con otra operación.</summary>
        private static async Task MoverStockAsync(Libreria db, IEnumerable<(int LibroId, int Delta)> cambios, string tipo,
            string motivo, string observacion, string usuario, int devolucionId, CancellationToken ct)
        {
            foreach (var (libroId, delta) in cambios.Where(c => c.Delta != 0).OrderBy(c => c.LibroId))
            {
                var movimiento = await RegistroStock.AplicarAsync(db, libroId, delta, tipo, usuario, motivo, observacion,
                    Devolucion.FormatearComprobante(devolucionId), ct);
                if (movimiento == null)
                {
                    var titulo = await db.Libros.Where(l => l.LIB_ID == libroId).Select(l => l.LIB_Titulo).FirstAsync(ct);
                    throw new ReglaNegocioException($"No se puede anular: '{titulo}' no tiene stock suficiente.");
                }
                db.MovimientosStock.Add(movimiento);
            }
        }

        private static string ValidarMotivo(string? motivo)
        {
            motivo = motivo?.Trim() ?? "";
            return motivo.Length is >= LargoMotivoMinimo and <= LargoMotivo
                ? motivo
                : throw new ValidacionException("Motivo", $"Indicá el motivo (entre {LargoMotivoMinimo} y {LargoMotivo} caracteres).");
        }

        private static void ValidarItems(IReadOnlyList<ItemDevolucion>? items)
        {
            string? error =
                items == null || items.Count == 0 ? "Indicá al menos un libro para devolver."
                : items.Any(i => i.Cantidad <= 0) ? "Las cantidades a devolver tienen que ser mayores a cero."
                : items.Any(i => i.Danados < 0 || i.Danados > i.Cantidad) ? "Los dañados no pueden superar la cantidad que se devuelve."
                : items.DistinctBy(i => i.DetalleId).Count() != items.Count ? "Hay un libro repetido."
                : null;
            if (error != null) throw new ValidacionException("Items", error);
        }

        private static string UsuarioDeSesion() =>
            Sesion.Instancia.Usuario?.USU_Nombre ?? throw new AccesoDenegadoException("sesión iniciada");
    }
}
