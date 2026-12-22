using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using System.Linq.Expressions;

namespace Controladora
{
    public interface ICajaService
    {
        /// <summary>La caja abierta, o null si no hay ninguna.</summary>
        Task<CajaActivaDTO?> ObtenerCajaActivaAsync(CancellationToken ct = default);

        /// <summary>Abre una caja con el fondo inicial indicado. Devuelve su Id.</summary>
        Task<int> AbrirCajaAsync(decimal montoInicial, CancellationToken ct = default);

        /// <summary>Vista previa del arqueo (lo que el sistema dice que debería haber), sin cerrar.</summary>
        Task<ArqueoCajaDTO> ObtenerArqueoAsync(int cajaId, CancellationToken ct = default);

        /// <summary>Cierra la caja con el efectivo contado. Devuelve el arqueo definitivo con la diferencia.</summary>
        Task<ArqueoCajaDTO> CerrarCajaAsync(int cajaId, decimal efectivoContado, string? observaciones, CancellationToken ct = default);

        /// <summary>Una página del historial de cajas cerradas, con las métricas de todo el resultado filtrado.</summary>
        Task<PaginaHistorialCajas> BuscarHistorialAsync(FiltroHistorialCajas filtro, int pagina, int tamañoPagina, CancellationToken ct = default);

        /// <summary>Desglose por medio de pago y observaciones de una caja cerrada.</summary>
        Task<CajaDetalleDTO> ObtenerDetalleCajaAsync(int cajaId, CancellationToken ct = default);

        /// <summary>Usuarios que abrieron o cerraron alguna caja (opciones del filtro por cajero).</summary>
        Task<IReadOnlyList<UsuarioCajaDTO>> ObtenerUsuariosConCajasAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// Control de caja diaria: apertura con fondo inicial, ventas asociadas a la caja abierta y cierre con arqueo.
    /// <list type="bullet">
    /// <item>Nunca hay más de una caja abierta: lo valida este servicio y lo garantiza el índice único filtrado
    /// <c>UX_Cajas_UnaAbierta</c> (dos puestos abriendo a la vez no pueden ganar los dos).</item>
    /// <item>No se vende sin caja abierta: <see cref="FacadeVentas"/> bloquea la fila de la caja dentro de la misma
    /// transacción de la venta (<see cref="BloquearCajaAbiertaAsync"/>) y el cierre bloquea la misma fila antes de
    /// totalizar. Así ninguna venta queda afuera del arqueo ni entra en una caja ya cerrada.</item>
    /// <item>El arqueo cuenta las ventas y los movimientos no anulados; efectivo esperado = monto inicial + ventas en
    /// efectivo + ingresos − egresos − reintegros en efectivo de ventas de otras cajas anuladas durante esta.</item>
    /// <item>Permisos exigidos en esta capa: <c>AbrirCaja</c> y <c>CerrarCaja</c>.</item>
    /// </list>
    /// </summary>
    public sealed class CajaService : ICajaService
    {
        public const decimal MontoMaximo = 9_999_999_999.99m;   // decimal(18,2) holgado y a salvo de typos
        private const int LargoObservaciones = 500;

        private static readonly Lazy<CajaService> instancia = new(() => new CajaService());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static CajaService Instancia => instancia.Value;

        private CajaService() { }

        public async Task<CajaActivaDTO?> ObtenerCajaActivaAsync(CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.Cajas.AsNoTracking()
                .Where(c => c.CAJ_Estado == EstadoCaja.Abierta)
                .Select(c => new CajaActivaDTO(c.CAJ_ID, c.CAJ_FechaApertura, c.CAJ_UsuarioApertura.USU_Nombre, c.CAJ_MontoInicial))
                .FirstOrDefaultAsync(ct);
        }

        public async Task<int> AbrirCajaAsync(decimal montoInicial, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir("AbrirCaja");
            var usuarioId = UsuarioLogueadoId();

            if (montoInicial < 0)
                throw new ValidacionException("MontoInicial", "El monto inicial no puede ser negativo.");
            if (montoInicial > MontoMaximo)
                throw new ValidacionException("MontoInicial", "El monto inicial es demasiado grande. Revisá el importe.");
            if (decimal.Round(montoInicial, 2) != montoInicial)
                throw new ValidacionException("MontoInicial", "El monto inicial admite hasta dos decimales.");

            await using var db = new Libreria();
            var abierta = await db.Cajas.AsNoTracking()
                .Where(c => c.CAJ_Estado == EstadoCaja.Abierta)
                .Select(c => new { c.CAJ_ID, c.CAJ_UsuarioApertura.USU_Nombre })
                .FirstOrDefaultAsync(ct);
            if (abierta != null)
                throw new ReglaNegocioException($"Ya hay una caja abierta (caja #{abierta.CAJ_ID}, de {abierta.USU_Nombre}). Cerrala antes de abrir otra.");

            var caja = new Caja
            {
                CAJ_Estado = EstadoCaja.Abierta,
                CAJ_FechaApertura = DateTime.Now,
                CAJ_UsuarioAperturaId = usuarioId,
                CAJ_MontoInicial = montoInicial,
            };
            db.Cajas.Add(caja);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // Otro puesto abrió una caja entre la verificación y el guardado: el índice único lo frenó.
                throw new ReglaNegocioException("Otro usuario acaba de abrir una caja. Actualizá la pantalla para verla.");
            }
            return caja.CAJ_ID;
        }

        public async Task<ArqueoCajaDTO> ObtenerArqueoAsync(int cajaId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var caja = await db.Cajas.AsNoTracking()
                .Where(c => c.CAJ_ID == cajaId)
                .Select(c => new { c.CAJ_ID, c.CAJ_FechaApertura, Usuario = c.CAJ_UsuarioApertura.USU_Nombre, c.CAJ_MontoInicial })
                .FirstOrDefaultAsync(ct)
                ?? throw new ReglaNegocioException("La caja ya no existe.");

            var totales = await TotalizarAsync(db, cajaId, ct);
            return Arqueo(caja.CAJ_ID, caja.CAJ_FechaApertura, caja.Usuario, caja.CAJ_MontoInicial, totales);
        }

        public async Task<ArqueoCajaDTO> CerrarCajaAsync(int cajaId, decimal efectivoContado, string? observaciones, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir("CerrarCaja");
            var usuarioId = UsuarioLogueadoId();
            observaciones = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim();

            if (efectivoContado < 0)
                throw new ValidacionException("EfectivoContado", "El efectivo contado no puede ser negativo.");
            if (efectivoContado > MontoMaximo)
                throw new ValidacionException("EfectivoContado", "El efectivo contado es demasiado grande. Revisá el importe.");
            if (decimal.Round(efectivoContado, 2) != efectivoContado)
                throw new ValidacionException("EfectivoContado", "El efectivo contado admite hasta dos decimales.");
            if (observaciones?.Length > LargoObservaciones)
                throw new ValidacionException("Observaciones", $"Las observaciones no pueden superar los {LargoObservaciones} caracteres.");

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // Bloquea la fila de la caja: espera a que terminen las ventas en curso (que la bloquean al registrarse)
            // y frena las nuevas hasta que el cierre se confirme. Ninguna venta queda afuera del arqueo.
            var caja = await db.Cajas
                .FromSqlInterpolated($"SELECT * FROM Cajas WITH (UPDLOCK, ROWLOCK) WHERE CAJ_ID = {cajaId}")
                .FirstOrDefaultAsync(ct)
                ?? throw new ReglaNegocioException("La caja ya no existe.");
            if (caja.CAJ_Estado == EstadoCaja.Cerrada)
                throw new ReglaNegocioException($"La caja #{cajaId} ya fue cerrada{(caja.CAJ_FechaCierre is DateTime f ? $" el {f:dd/MM HH:mm}" : "")}.");

            var totales = await TotalizarAsync(db, cajaId, ct);
            var esperado = totales.EfectivoEsperado(caja.CAJ_MontoInicial);
            var diferencia = efectivoContado - esperado;

            // Un sobrante o faltante tiene que quedar explicado.
            if (diferencia != 0 && observaciones == null)
                throw new ValidacionException("Observaciones",
                    $"{ArqueoCajaDTO.DescribirDiferencia(diferencia)}: explicá la diferencia en las observaciones.");

            var ahora = DateTime.Now;
            caja.CAJ_Estado = EstadoCaja.Cerrada;
            caja.CAJ_FechaCierre = ahora;
            caja.CAJ_UsuarioCierreId = usuarioId;
            caja.CAJ_CantidadVentas = totales.CantidadVentas;
            caja.CAJ_TotalVentas = totales.PorMedio.Sum(t => t.Total);
            caja.CAJ_ReintegrosEfectivo = totales.Reintegros;
            caja.CAJ_IngresosEfectivo = totales.Ingresos;
            caja.CAJ_EgresosEfectivo = totales.Egresos;
            caja.CAJ_DevolucionesEfectivo = totales.Devoluciones;
            caja.CAJ_CobrosEfectivo = totales.Cobros;
            caja.CAJ_CobrosOtrosMedios = totales.CobrosOtrosMedios;
            caja.CAJ_EfectivoEsperado = esperado;
            caja.CAJ_EfectivoContado = efectivoContado;
            caja.CAJ_Diferencia = diferencia;
            caja.CAJ_Observaciones = observaciones;

            foreach (var t in totales.PorMedio)
            {
                db.CajaTotalesMedio.Add(new CajaTotalMedio
                {
                    CAJ_ID = cajaId,
                    MP_ID = t.MetodoPagoId,
                    CTM_MedioPago = t.MedioPago,
                    CTM_EsEfectivo = t.EsEfectivo,
                    CTM_Cantidad = t.Cantidad,
                    CTM_Total = t.Total,
                });
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            var usuarioApertura = await db.Usuarios.AsNoTracking()
                .Where(u => u.USU_ID == caja.CAJ_UsuarioAperturaId).Select(u => u.USU_Nombre).FirstAsync(ct);
            return Arqueo(cajaId, caja.CAJ_FechaApertura, usuarioApertura, caja.CAJ_MontoInicial, totales, ahora, efectivoContado);
        }

        private static ArqueoCajaDTO Arqueo(int cajaId, DateTime fechaApertura, string usuarioApertura, decimal montoInicial,
            TotalesCaja totales, DateTime? fechaCierre = null, decimal? contado = null) => new()
        {
            CajaId = cajaId,
            FechaApertura = fechaApertura,
            UsuarioApertura = usuarioApertura,
            MontoInicial = montoInicial,
            TotalesPorMedio = totales.PorMedio,
            CantidadVentas = totales.CantidadVentas,
            TotalVentas = totales.PorMedio.Sum(t => t.Total),
            ReintegrosEfectivo = totales.Reintegros,
            CantidadReintegros = totales.CantidadReintegros,
            IngresosEfectivo = totales.Ingresos,
            EgresosEfectivo = totales.Egresos,
            DevolucionesEfectivo = totales.Devoluciones,
            CantidadDevoluciones = totales.CantidadDevoluciones,
            DevolucionesOtrosMedios = totales.DevolucionesOtrosMedios,
            CobrosEfectivo = totales.Cobros,
            CobrosOtrosMedios = totales.CobrosOtrosMedios,
            CantidadCobros = totales.CantidadCobros,
            FechaCierre = fechaCierre,
            Contado = contado,
        };

        /// <summary>
        /// Para las operaciones que mueven efectivo: la caja abierta, bloqueada hasta el fin de la transacción,
        /// o null si no hay ninguna. Se llama dentro de la transacción ya iniciada.
        /// </summary>
        internal static async Task<Caja?> BloquearCajaAbiertaAsync(Libreria db, CancellationToken ct)
        {
            var id = await db.Cajas
                .Where(c => c.CAJ_Estado == EstadoCaja.Abierta)
                .Select(c => (int?)c.CAJ_ID)
                .FirstOrDefaultAsync(ct);
            if (id is null) return null;

            // Se bloquea por clave primaria, el mismo recurso que bloquea el cierre. (Bloquear filtrando por estado
            // puede resolverse sólo con el índice filtrado y no tocar la fila: entonces el cierre no esperaría a esta
            // venta, la dejaría afuera del arqueo y terminaría en deadlock al actualizar el índice.)
            var caja = await db.Cajas
                .FromSqlInterpolated($"SELECT * FROM Cajas WITH (UPDLOCK, ROWLOCK) WHERE CAJ_ID = {id.Value}")
                .FirstOrDefaultAsync(ct);
            return caja?.CAJ_Estado == EstadoCaja.Abierta ? caja : null;   // se cerró entre la búsqueda y el bloqueo
        }

        #region Historial de cajas cerradas

        /// <summary>Permiso para consultar el historial (incluye diferencias de arqueo: es información sensible).</summary>
        public const string PermisoHistorial = "VerHistorialCajas";
        public const int TamañoPaginaMaximo = 500;

        // Proyección única para la grilla y el detalle. Lee la foto guardada al cerrar, no recalcula.
        private static readonly Expression<Func<Caja, CajaHistorialDTO>> AHistorial = c => new CajaHistorialDTO
        {
            Id = c.CAJ_ID,
            FechaApertura = c.CAJ_FechaApertura,
            UsuarioApertura = c.CAJ_UsuarioApertura.USU_Nombre,
            FechaCierre = c.CAJ_FechaCierre!.Value,
            UsuarioCierre = c.CAJ_UsuarioCierre!.USU_Nombre,
            MontoInicial = c.CAJ_MontoInicial,
            CantidadVentas = c.CAJ_CantidadVentas ?? 0,
            TotalVentas = c.CAJ_TotalVentas ?? 0m,
            ReintegrosEfectivo = c.CAJ_ReintegrosEfectivo ?? 0m,
            IngresosEfectivo = c.CAJ_IngresosEfectivo ?? 0m,
            EgresosEfectivo = c.CAJ_EgresosEfectivo ?? 0m,
            DevolucionesEfectivo = c.CAJ_DevolucionesEfectivo ?? 0m,
            CobrosEfectivo = c.CAJ_CobrosEfectivo ?? 0m,
            CobrosOtrosMedios = c.CAJ_CobrosOtrosMedios ?? 0m,
            EfectivoEsperado = c.CAJ_EfectivoEsperado ?? 0m,
            EfectivoContado = c.CAJ_EfectivoContado ?? 0m,
            Diferencia = c.CAJ_Diferencia ?? 0m,
            Observaciones = c.CAJ_Observaciones,
        };

        public async Task<PaginaHistorialCajas> BuscarHistorialAsync(FiltroHistorialCajas filtro, int pagina, int tamañoPagina,
            CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoHistorial);
            if (filtro.Desde is DateTime desde && filtro.Hasta is DateTime hasta && desde.Date > hasta.Date)
                throw new ValidacionException("Desde", "El período es inválido: \"desde\" es posterior a \"hasta\".");
            tamañoPagina = Math.Clamp(tamañoPagina, 1, TamañoPaginaMaximo);
            pagina = Math.Max(1, pagina);

            await using var db = new Libreria();
            var query = FiltrarHistorial(db.Cajas.AsNoTracking(), filtro);

            // Una sola consulta agregada sobre todo el resultado (no sólo la página visible).
            var metricas = await query
                .GroupBy(_ => 1)
                .Select(g => new MetricasHistorialCajas
                {
                    CantidadCajas = g.Count(),
                    TotalRecaudado = g.Sum(c => c.CAJ_TotalVentas) ?? 0m,
                    DiferenciaNeta = g.Sum(c => c.CAJ_Diferencia) ?? 0m,
                    TotalFaltantes = g.Sum(c => c.CAJ_Diferencia < 0 ? -c.CAJ_Diferencia : 0m) ?? 0m,
                    CajasConFaltante = g.Count(c => c.CAJ_Diferencia < 0),
                })
                .FirstOrDefaultAsync(ct) ?? new MetricasHistorialCajas();

            var cajas = await query
                .OrderByDescending(c => c.CAJ_FechaApertura).ThenByDescending(c => c.CAJ_ID)
                .Skip((pagina - 1) * tamañoPagina).Take(tamañoPagina)
                .Select(AHistorial)
                .ToListAsync(ct);

            return new PaginaHistorialCajas { Cajas = cajas, Metricas = metricas };
        }

        public async Task<CajaDetalleDTO> ObtenerDetalleCajaAsync(int cajaId, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoHistorial);

            await using var db = new Libreria();
            var caja = await db.Cajas.AsNoTracking()
                .Where(c => c.CAJ_ID == cajaId && c.CAJ_Estado == EstadoCaja.Cerrada)
                .Select(AHistorial)
                .FirstOrDefaultAsync(ct)
                ?? throw new ReglaNegocioException($"La caja #{cajaId} no existe o todavía no se cerró.");

            var totales = await db.CajaTotalesMedio.AsNoTracking()
                .Where(t => t.CAJ_ID == cajaId)
                .OrderByDescending(t => t.CTM_EsEfectivo).ThenBy(t => t.CTM_MedioPago)
                .Select(t => new TotalMedioCajaDTO(t.MP_ID, t.CTM_MedioPago, t.CTM_EsEfectivo, t.CTM_Cantidad, t.CTM_Total))
                .ToListAsync(ct);

            var anuladasLuego = await db.Ventas.CountAsync(
                v => v.CAJ_ID == cajaId && v.VEN_Anulada && v.VEN_FechaAnulacion > caja.FechaCierre, ct);

            // Se puede calcular ahora: las devoluciones de una caja cerrada ya no se agregan ni se anulan.
            var otrosMedios = await Reintegrado(db, cajaId)
                .Where(r => r.RDV_Pago.PAG_MetodoPago.MP_Tipo != TipoMedioPago.Efectivo
                            && r.RDV_Pago.PAG_MetodoPago.MP_Tipo != TipoMedioPago.CuentaCorriente)
                .SumAsync(r => r.RDV_Monto, ct);

            return new CajaDetalleDTO
            {
                Caja = caja, TotalesPorMedio = totales, VentasAnuladasLuego = anuladasLuego, DevolucionesOtrosMedios = otrosMedios,
            };
        }

        public async Task<IReadOnlyList<UsuarioCajaDTO>> ObtenerUsuariosConCajasAsync(CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoHistorial);

            await using var db = new Libreria();
            return await db.Usuarios.AsNoTracking()
                .Where(u => db.Cajas.Any(c => c.CAJ_Estado == EstadoCaja.Cerrada &&
                                              (c.CAJ_UsuarioAperturaId == u.USU_ID || c.CAJ_UsuarioCierreId == u.USU_ID)))
                .OrderBy(u => u.USU_Nombre)
                .Select(u => new UsuarioCajaDTO(u.USU_ID, u.USU_Nombre))
                .ToListAsync(ct);
        }

        /// <summary>Cajas cerradas; período sobre la fecha de apertura; el usuario coincide si abrió o cerró.</summary>
        private static IQueryable<Caja> FiltrarHistorial(IQueryable<Caja> query, FiltroHistorialCajas filtro)
        {
            query = query.Where(c => c.CAJ_Estado == EstadoCaja.Cerrada);

            if (filtro.Desde is DateTime desde)
                query = query.Where(c => c.CAJ_FechaApertura >= desde.Date);

            if (filtro.Hasta is DateTime hasta)
            {
                var hastaExclusivo = hasta.Date.AddDays(1);   // incluye todo el día "hasta"
                query = query.Where(c => c.CAJ_FechaApertura < hastaExclusivo);
            }

            if (filtro.UsuarioId is int usuarioId)
                query = query.Where(c => c.CAJ_UsuarioAperturaId == usuarioId || c.CAJ_UsuarioCierreId == usuarioId);

            return query;
        }

        #endregion

        public const string MensajeSinCajaAbierta =
            "No hay una caja abierta. Abrí la caja desde Ventas antes de registrar ventas.";

        /// <summary>
        /// El efectivo que tiene que haber ahora en la caja (tope de reintegros y egresos). Si la caja está bloqueada,
        /// el saldo no cambia hasta el fin de la transacción.
        /// </summary>
        internal static async Task<decimal> EfectivoDisponibleAsync(Libreria db, Caja caja, CancellationToken ct) =>
            (await TotalizarAsync(db, caja.CAJ_ID, ct)).EfectivoEsperado(caja.CAJ_MontoInicial);

        private sealed record TotalesCaja(List<TotalMedioCajaDTO> PorMedio, int CantidadVentas, decimal Reintegros,
            int CantidadReintegros, decimal Ingresos, decimal Egresos, decimal Devoluciones, int CantidadDevoluciones,
            decimal DevolucionesOtrosMedios, decimal Cobros, decimal CobrosOtrosMedios, int CantidadCobros)
        {
            public decimal EfectivoEsperado(decimal montoInicial) =>
                montoInicial + PorMedio.Where(t => t.EsEfectivo).Sum(t => t.Total) + Ingresos + Cobros - Egresos - Reintegros - Devoluciones;
        }

        /// <summary>Lo reintegrado por las devoluciones no anuladas de la caja.</summary>
        private static IQueryable<ReintegroDevolucion> Reintegrado(Libreria db, int cajaId) =>
            db.ReintegrosDevolucion.AsNoTracking().Where(r => r.RDV_Devolucion.CAJ_ID == cajaId && !r.RDV_Devolucion.DEV_Anulada);

        /// <summary>
        /// Ventas no anuladas de la caja, agrupadas por medio de pago (una venta combinada suma a cada medio lo
        /// suyo), efectivo que salió de ella por anular ventas de otras cajas, ingresos y egresos manuales,
        /// devoluciones y cobros de cuenta corriente no anulados. Los cobros no son ventas: la venta se contó al fiarla.
        /// </summary>
        private static async Task<TotalesCaja> TotalizarAsync(Libreria db, int cajaId, CancellationToken ct)
        {
            var filas = await db.PagosVenta.AsNoTracking()
                .Where(p => p.PAG_Venta.CAJ_ID == cajaId && !p.PAG_Venta.VEN_Anulada)
                .GroupBy(p => new { p.MP_ID, p.PAG_MetodoPago.MP_Nombre, p.PAG_MetodoPago.MP_Tipo })
                .Select(g => new { g.Key.MP_ID, Medio = g.Key.MP_Nombre, Tipo = g.Key.MP_Tipo, Cantidad = g.Select(p => p.VEN_ID).Distinct().Count(), Total = g.Sum(p => p.PAG_Monto) })
                .ToListAsync(ct);

            var cantidad = await db.Ventas.CountAsync(v => v.CAJ_ID == cajaId && !v.VEN_Anulada, ct);
            var totales = filas
                .Select(f => new TotalMedioCajaDTO(f.MP_ID, f.Medio, f.Tipo == TipoMedioPago.Efectivo, f.Cantidad, f.Total))
                .OrderByDescending(t => t.EsEfectivo).ThenBy(t => t.MedioPago)
                .ToList();

            var reintegros = await db.PagosVenta.AsNoTracking()
                .Where(p => p.PAG_Venta.CAJ_ReintegroID == cajaId && p.PAG_MetodoPago.MP_Tipo == TipoMedioPago.Efectivo)
                .Select(p => new { p.VEN_ID, p.PAG_Monto })
                .ToListAsync(ct);

            var movimientos = await db.MovimientosCaja.AsNoTracking()
                .Where(m => m.CAJ_ID == cajaId && !m.MCJ_Anulado)
                .GroupBy(m => m.MCJ_Tipo)
                .Select(g => new { Tipo = g.Key, Total = g.Sum(m => m.MCJ_Importe) })
                .ToDictionaryAsync(g => g.Tipo, g => g.Total, ct);

            // Lo que se descontó de una cuenta corriente no es dinero devuelto: no cuenta en la caja.
            var devoluciones = await Reintegrado(db, cajaId)
                .Where(r => r.RDV_Pago.PAG_MetodoPago.MP_Tipo != TipoMedioPago.CuentaCorriente)
                .Select(r => new { r.DEV_ID, r.RDV_Monto, Efectivo = r.RDV_Pago.PAG_MetodoPago.MP_Tipo == TipoMedioPago.Efectivo })
                .ToListAsync(ct);
            var enEfectivo = devoluciones.Where(d => d.Efectivo).ToList();

            var cobros = await db.CobrosCuenta.AsNoTracking()
                .Where(c => c.CAJ_ID == cajaId && !c.COB_Anulado)
                .Select(c => new { c.COB_Importe, Efectivo = c.COB_MetodoPago.MP_Tipo == TipoMedioPago.Efectivo })
                .ToListAsync(ct);

            return new TotalesCaja(totales, cantidad, reintegros.Sum(r => r.PAG_Monto),
                reintegros.Select(r => r.VEN_ID).Distinct().Count(),
                movimientos.GetValueOrDefault(TipoMovimientoCaja.Ingreso), movimientos.GetValueOrDefault(TipoMovimientoCaja.Egreso),
                enEfectivo.Sum(d => d.RDV_Monto), enEfectivo.Select(d => d.DEV_ID).Distinct().Count(),
                devoluciones.Where(d => !d.Efectivo).Sum(d => d.RDV_Monto),
                cobros.Where(c => c.Efectivo).Sum(c => c.COB_Importe), cobros.Where(c => !c.Efectivo).Sum(c => c.COB_Importe), cobros.Count);
        }

        private static int UsuarioLogueadoId() =>
            Sesion.Instancia.Usuario?.USU_ID
            ?? throw new AccesoDenegadoException("sesión iniciada");
    }
}
