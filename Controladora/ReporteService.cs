using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Controladora
{
    /// <summary>
    /// Lógica analítica del Centro de Reportes. Reglas de rendimiento:
    /// <list type="bullet">
    /// <item>DbContext propio por reporte y todas las consultas con AsNoTracking.</item>
    /// <item>Las agregaciones (GroupBy, Sum, Count, Max) se resuelven en SQL; a memoria sólo llegan filas ya agregadas
    /// (como mucho una por día del período), nunca las ventas o detalles individuales.</item>
    /// <item>Lo único que se hace en C# es agrupar días en semanas/meses y completar períodos sin ventas.</item>
    /// </list>
    /// Las ventas anuladas se excluyen de todos los reportes de ventas. Las devoluciones vigentes restan en la fecha en que
    /// se hicieron, no en la de la venta: un período puede dar negativo.
    /// </summary>
    public sealed class ReporteService
    {
        private static readonly Lazy<ReporteService> instancia = new(() => new ReporteService());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static ReporteService Instancia => instancia.Value;
        private ReporteService() { }

        private static CultureInfo Cultura => CultureInfo.CurrentCulture;   // la que fija CulturaRegional al iniciar

        public async Task<ResultadoReporte> GenerarAsync(ParametrosReporte p, CancellationToken ct = default)
        {
            if (p.Hasta.Date < p.Desde.Date)
                throw new ValidacionException(nameof(p.Hasta), "La fecha \"hasta\" no puede ser anterior a \"desde\".");

            await using var db = new Libreria();
            return p.Tipo switch
            {
                TipoReporte.VentasPorPeriodo => await VentasPorPeriodoAsync(db, p, ct),
                TipoReporte.VentasPorMedioPago => await VentasPorMedioPagoAsync(db, p, ct),
                TipoReporte.RankingProductos => await RankingProductosAsync(db, p, ct),
                TipoReporte.StockSinMovimiento => await StockSinMovimientoAsync(db, p, ct),
                TipoReporte.ValorizacionStock => await ValorizacionStockAsync(db, p, ct),
                TipoReporte.MejoresClientes => await MejoresClientesAsync(db, p, ct),
                TipoReporte.ComprasPorProveedor => await ComprasPorProveedorAsync(db, p, ct),
                TipoReporte.OrdenesReposicion => await OrdenesReposicionAsync(db, p, ct),
                TipoReporte.CuentasCorrientes => await CuentasCorrientesAsync(db, ct),
                _ => throw new ArgumentOutOfRangeException(nameof(p.Tipo)),
            };
        }

        #region Consultas base

        /// <summary>Ventas no anuladas del período (y medio de pago, si se filtró). Todavía no ejecuta nada.</summary>
        private static IQueryable<Venta> Ventas(Libreria db, ParametrosReporte p)
        {
            DateTime desde = p.Desde.Date, hastaExclusivo = p.Hasta.Date.AddDays(1);
            var q = db.Ventas.AsNoTracking().Where(v => !v.VEN_Anulada && v.VEN_Fecha >= desde && v.VEN_Fecha < hastaExclusivo);
            if (p.MetodoPagoId is int mp) q = q.Where(v => v.VEN_Pagos.Any(x => x.MP_ID == mp));
            return q;
        }

        /// <summary>Detalles de las ventas del período (mismos filtros), opcionalmente de una categoría.</summary>
        private static IQueryable<DetalleVenta> Detalles(Libreria db, ParametrosReporte p)
        {
            DateTime desde = p.Desde.Date, hastaExclusivo = p.Hasta.Date.AddDays(1);
            var q = db.DetallesVenta.AsNoTracking()
                .Where(d => !d.DV_Venta.VEN_Anulada && d.DV_Venta.VEN_Fecha >= desde && d.DV_Venta.VEN_Fecha < hastaExclusivo);
            if (p.MetodoPagoId is int mp) q = q.Where(d => d.DV_Venta.VEN_Pagos.Any(x => x.MP_ID == mp));
            if (p.GeneroId is int g) q = q.Where(d => d.DV_Libro.GEN_ID == g);
            return q;
        }

        /// <summary>Devoluciones vigentes hechas en el período (mismos filtros que <see cref="Ventas"/>).</summary>
        private static IQueryable<Devolucion> Devoluciones(Libreria db, ParametrosReporte p)
        {
            DateTime desde = p.Desde.Date, hastaExclusivo = p.Hasta.Date.AddDays(1);
            var q = db.Devoluciones.AsNoTracking().Where(d => !d.DEV_Anulada && d.DEV_Fecha >= desde && d.DEV_Fecha < hastaExclusivo);
            if (p.MetodoPagoId is int mp) q = q.Where(d => d.DEV_Venta.VEN_Pagos.Any(x => x.MP_ID == mp));
            return q;
        }

        /// <summary>Detalles de las devoluciones del período (mismos filtros que <see cref="Detalles"/>).</summary>
        private static IQueryable<DetalleDevolucion> DetallesDevueltos(Libreria db, ParametrosReporte p)
        {
            var q = Devoluciones(db, p).SelectMany(d => d.DEV_Detalles);
            if (p.GeneroId is int g) q = q.Where(d => d.DDV_DetalleVenta.DV_Libro.GEN_ID == g);
            return q;
        }

        // Con filtro por medio, de una venta combinada cuenta sólo lo que se cobró con ese medio: los importes salen de los
        // pagos y los reintegros, y el costo se toma en la misma proporción. Las unidades no se dividen. Como una venta no
        // repite medio, cruzarla con sus pagos filtrados deja una sola fila por venta.

        private sealed class VentaImporte
        {
            public Venta Venta { get; init; } = null!;
            public decimal Importe { get; init; }
        }

        private sealed class DevolucionImporte
        {
            public Devolucion Devolucion { get; init; } = null!;
            public decimal Importe { get; init; }
        }

        /// <summary>Unidades y costo de un detalle. <see cref="Fecha"/>: el día de la venta o de la devolución.</summary>
        private sealed class CostoDetalle
        {
            public DateTime Fecha { get; init; }
            public int Unidades { get; init; }
            public decimal Costo { get; init; }
        }

        private static IQueryable<VentaImporte> ImportesVentas(Libreria db, ParametrosReporte p) =>
            p.MetodoPagoId is int mp
                ? Ventas(db, p).SelectMany(v => v.VEN_Pagos.Where(x => x.MP_ID == mp), (v, x) => new VentaImporte { Venta = v, Importe = x.PAG_Monto })
                : Ventas(db, p).Select(v => new VentaImporte { Venta = v, Importe = v.VEN_Total });

        private static IQueryable<DevolucionImporte> ImportesDevoluciones(Libreria db, ParametrosReporte p) =>
            p.MetodoPagoId is int mp
                ? Devoluciones(db, p).SelectMany(d => d.DEV_Reintegros.Where(r => r.RDV_Pago.MP_ID == mp),
                    (d, r) => new DevolucionImporte { Devolucion = d, Importe = r.RDV_Monto })
                : Devoluciones(db, p).Select(d => new DevolucionImporte { Devolucion = d, Importe = d.DEV_Total });

        private static IQueryable<CostoDetalle> CostosVentas(Libreria db, ParametrosReporte p) =>
            p.MetodoPagoId is int mp
                ? Detalles(db, p).SelectMany(d => d.DV_Venta.VEN_Pagos.Where(x => x.MP_ID == mp), (d, x) => new CostoDetalle
                {
                    Fecha = d.DV_Venta.VEN_Fecha.Date,
                    Unidades = d.DV_Cantidad,
                    Costo = d.DV_Venta.VEN_Total == 0 ? d.DV_Cantidad * d.DV_CostoUnitario
                        : d.DV_Cantidad * d.DV_CostoUnitario * x.PAG_Monto / d.DV_Venta.VEN_Total,
                })
                : Detalles(db, p).Select(d => new CostoDetalle
                {
                    Fecha = d.DV_Venta.VEN_Fecha.Date, Unidades = d.DV_Cantidad, Costo = d.DV_Cantidad * d.DV_CostoUnitario,
                });

        /// <summary>Lo devuelto; el costo, sólo el de los libros que volvieron sanos.</summary>
        private static IQueryable<CostoDetalle> CostosDevueltos(Libreria db, ParametrosReporte p) =>
            p.MetodoPagoId is int mp
                ? DetallesDevueltos(db, p).SelectMany(d => d.DDV_Devolucion.DEV_Venta.VEN_Pagos.Where(x => x.MP_ID == mp), (d, x) => new CostoDetalle
                {
                    Fecha = d.DDV_Devolucion.DEV_Fecha.Date,
                    Unidades = d.DDV_Cantidad,
                    Costo = x.PAG_Venta.VEN_Total == 0 ? (d.DDV_Cantidad - d.DDV_Danados) * d.DDV_DetalleVenta.DV_CostoUnitario
                        : (d.DDV_Cantidad - d.DDV_Danados) * d.DDV_DetalleVenta.DV_CostoUnitario * x.PAG_Monto / x.PAG_Venta.VEN_Total,
                })
                : DetallesDevueltos(db, p).Select(d => new CostoDetalle
                {
                    Fecha = d.DDV_Devolucion.DEV_Fecha.Date,
                    Unidades = d.DDV_Cantidad,
                    Costo = (d.DDV_Cantidad - d.DDV_Danados) * d.DDV_DetalleVenta.DV_CostoUnitario,
                });

        /// <summary>KPIs de ventas: consultas agregadas (cabeceras y detalles), sin materializar ventas.</summary>
        public async Task<ResumenKpisDTO> ObtenerKpisVentasAsync(ParametrosReporte p, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await KpisAsync(db, p, ct);
        }

        private static async Task<ResumenKpisDTO> KpisAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            var cabecera = await ImportesVentas(db, p)
                .GroupBy(_ => 1)
                .Select(g => new { Cantidad = g.Count(), Total = g.Sum(v => v.Importe) })
                .FirstOrDefaultAsync(ct);

            // Los KPIs de ventas son de toda la venta: la categoría no aplica (una venta puede tener varias).
            var sinCategoria = new ParametrosReporte { Desde = p.Desde, Hasta = p.Hasta, MetodoPagoId = p.MetodoPagoId };
            var detalle = await CostosVentas(db, sinCategoria)
                .GroupBy(_ => 1)
                .Select(g => new { Unidades = g.Sum(d => d.Unidades), Cmv = g.Sum(d => d.Costo) })
                .FirstOrDefaultAsync(ct);

            var devuelto = await ImportesDevoluciones(db, p).SumAsync(d => (decimal?)d.Importe, ct) ?? 0;
            var detalleDevuelto = await CostosDevueltos(db, sinCategoria)
                .GroupBy(_ => 1)
                .Select(g => new { Unidades = g.Sum(d => d.Unidades), Cmv = g.Sum(d => d.Costo) })
                .FirstOrDefaultAsync(ct);

            return new ResumenKpisDTO
            {
                CantidadVentas = cabecera?.Cantidad ?? 0,
                Vendido = cabecera?.Total ?? 0,
                Devuelto = devuelto,
                Unidades = (detalle?.Unidades ?? 0) - (detalleDevuelto?.Unidades ?? 0),
                CMV = Math.Round((detalle?.Cmv ?? 0) - (detalleDevuelto?.Cmv ?? 0), 2, MidpointRounding.AwayFromZero),
            };
        }

        /// <summary>
        /// Vendido y devuelto de cada medio, del que más factura al que menos. Una venta combinada cuenta en sus dos medios. Se unen en memoria (una fila por medio)
        /// porque puede haber devoluciones de un medio sin ventas en el período.
        /// </summary>
        private static async Task<List<VentasMedioPagoDTO>> PorMedioAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            var pagos = Ventas(db, p).SelectMany(v => v.VEN_Pagos);
            var reintegros = Devoluciones(db, p).SelectMany(d => d.DEV_Reintegros);
            if (p.MetodoPagoId is int mp)
            {
                pagos = pagos.Where(x => x.MP_ID == mp);
                reintegros = reintegros.Where(r => r.RDV_Pago.MP_ID == mp);
            }

            var filas = await pagos
                .GroupBy(x => x.PAG_MetodoPago.MP_Nombre)
                .Select(g => new VentasMedioPagoDTO { MedioPago = g.Key, CantidadVentas = g.Count(), Vendido = g.Sum(x => x.PAG_Monto) })
                .ToListAsync(ct);
            var devueltos = await reintegros
                .GroupBy(r => r.RDV_Pago.PAG_MetodoPago.MP_Nombre)
                .Select(g => new { Medio = g.Key, Total = g.Sum(r => r.RDV_Monto) })
                .ToListAsync(ct);
            foreach (var d in devueltos)
            {
                var fila = filas.FirstOrDefault(f => f.MedioPago == d.Medio);
                if (fila == null) filas.Add(fila = new VentasMedioPagoDTO { MedioPago = d.Medio });
                fila.Devuelto = d.Total;
            }
            return filas.OrderByDescending(f => f.Facturado).ToList();
        }

        #endregion

        #region 1. Ventas por período

        private static async Task<ResultadoReporte> VentasPorPeriodoAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            var kpis = await KpisAsync(db, p, ct);

            // Agregados diarios en SQL (CONVERT(date, VEN_Fecha)); a memoria llega una fila por día con ventas.
            var porDia = await ImportesVentas(db, p)
                .GroupBy(v => v.Venta.VEN_Fecha.Date)
                .Select(g => new { Dia = g.Key, Cantidad = g.Count(), Total = g.Sum(v => v.Importe) })
                .ToListAsync(ct);

            var detallePorDia = await CostosVentas(db, new ParametrosReporte { Desde = p.Desde, Hasta = p.Hasta, MetodoPagoId = p.MetodoPagoId })
                .GroupBy(d => d.Fecha)
                .Select(g => new { Dia = g.Key, Unidades = g.Sum(d => d.Unidades), Cmv = g.Sum(d => d.Costo) })
                .ToListAsync(ct);

            var devueltoPorDia = await ImportesDevoluciones(db, p)
                .GroupBy(d => d.Devolucion.DEV_Fecha.Date)
                .Select(g => new { Dia = g.Key, Total = g.Sum(d => d.Importe) })
                .ToListAsync(ct);

            var detalleDevueltoPorDia = await CostosDevueltos(db, new ParametrosReporte { Desde = p.Desde, Hasta = p.Hasta, MetodoPagoId = p.MetodoPagoId })
                .GroupBy(d => d.Fecha)
                .Select(g => new { Dia = g.Key, Unidades = g.Sum(d => d.Unidades), Cmv = g.Sum(d => d.Costo) })
                .ToListAsync(ct);

            var medios = (await PorMedioAsync(db, p, ct)).Where(m => m.Facturado > 0).ToList();   // una torta no admite negativos

            // Agrupación por semana/mes en memoria (son, como mucho, cientos de filas) y relleno de períodos vacíos
            // para que el gráfico de evolución no "salte" los días sin ventas.
            var ventasDia = porDia.ToDictionary(x => x.Dia);
            var detalleDia = detallePorDia.ToDictionary(x => x.Dia);
            var devueltoDia = devueltoPorDia.ToDictionary(x => x.Dia);
            var detalleDevueltoDia = detalleDevueltoPorDia.ToDictionary(x => x.Dia);
            var filas = new List<ReporteVentasDTO>();
            for (var dia = p.Desde.Date; dia <= p.Hasta.Date; dia = dia.AddDays(1))
            {
                var inicio = InicioPeriodo(dia, p.Agrupacion);
                var fila = filas.LastOrDefault();
                if (fila == null || fila.Inicio != inicio)
                {
                    fila = new ReporteVentasDTO { Inicio = inicio, Periodo = EtiquetaPeriodo(inicio, p.Agrupacion) };
                    filas.Add(fila);
                }
                if (ventasDia.TryGetValue(dia, out var v)) { fila.CantidadVentas += v.Cantidad; fila.Vendido += v.Total; }
                if (detalleDia.TryGetValue(dia, out var d)) { fila.Unidades += d.Unidades; fila.CMV += d.Cmv; }
                if (devueltoDia.TryGetValue(dia, out var dev)) fila.Devuelto += dev.Total;
                if (detalleDevueltoDia.TryGetValue(dia, out var dd)) { fila.Unidades -= dd.Unidades; fila.CMV -= dd.Cmv; }
            }
            filas.ForEach(f => f.CMV = Math.Round(f.CMV, 2, MidpointRounding.AwayFromZero));

            return new ResultadoReporte
            {
                Titulo = "Ventas y facturación por período",
                Descripcion = Descripcion(p, $"Agrupación {p.Agrupacion.ToString().ToLower()}"),
                Kpis = KpisVentas(kpis),
                Columnas = new()
                {
                    new(nameof(ReporteVentasDTO.Periodo), "Período", FormatoValor.Texto, 120),
                    new(nameof(ReporteVentasDTO.CantidadVentas), "Ventas", FormatoValor.Entero, 60),
                    new(nameof(ReporteVentasDTO.Unidades), "Unidades", FormatoValor.Entero, 60),
                    new(nameof(ReporteVentasDTO.Vendido), "Vendido", FormatoValor.Moneda),
                    new(nameof(ReporteVentasDTO.Devuelto), "Devuelto", FormatoValor.Moneda),
                    new(nameof(ReporteVentasDTO.Facturado), "Facturado", FormatoValor.Moneda),
                    new(nameof(ReporteVentasDTO.CMV), "CMV", FormatoValor.Moneda),
                    new(nameof(ReporteVentasDTO.GananciaBruta), "Ganancia bruta", FormatoValor.Moneda),
                    new(nameof(ReporteVentasDTO.Margen), "Margen", FormatoValor.Porcentaje, 60),
                    new(nameof(ReporteVentasDTO.TicketPromedio), "Ticket promedio", FormatoValor.Moneda),
                },
                Filas = filas,
                TipoFila = typeof(ReporteVentasDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Lineas,
                        Titulo = "Evolución de ventas",
                        Etiquetas = filas.Select(f => f.Periodo).ToArray(),
                        Series = new()
                        {
                            new("Facturado", filas.Select(f => (double)f.Facturado).ToArray()),
                            new("Ganancia bruta", filas.Select(f => (double)f.GananciaBruta).ToArray()),
                        },
                    },
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Torta,
                        Titulo = "Facturación por medio de pago",
                        Etiquetas = medios.Select(m => m.MedioPago).ToArray(),
                        Series = new() { new("Facturado", medios.Select(m => (double)m.Facturado).ToArray()) },
                    },
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Barras,
                        Titulo = "Cantidad de ventas",
                        Etiquetas = filas.Select(f => f.Periodo).ToArray(),
                        Series = new() { new("Ventas", filas.Select(f => (double)f.CantidadVentas).ToArray()) },
                        FormatoValores = FormatoValor.Entero,
                    },
                },
            };
        }

        private static DateTime InicioPeriodo(DateTime dia, Agrupacion agrupacion) => agrupacion switch
        {
            Agrupacion.Semanal => dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7)),   // lunes de esa semana
            Agrupacion.Mensual => new DateTime(dia.Year, dia.Month, 1),
            _ => dia,
        };

        private static string EtiquetaPeriodo(DateTime inicio, Agrupacion agrupacion) => agrupacion switch
        {
            Agrupacion.Semanal => $"Sem. {inicio:dd/MM}",
            Agrupacion.Mensual => Cultura.TextInfo.ToTitleCase(inicio.ToString("MMM yyyy", Cultura)),
            _ => inicio.ToString("dd/MM"),
        };

        private static List<KpiDTO> KpisVentas(ResumenKpisDTO k) => new()
        {
            new("Recaudación total", k.TotalFacturado, FormatoValor.Moneda,
                (k.Devuelto == 0 ? "" : $"Devuelto {k.Devuelto.ToString("C0", Cultura)} · ") + $"CMV {k.CMV.ToString("C0", Cultura)}"),
            new("Ganancia bruta", k.GananciaBruta, FormatoValor.Moneda, $"Margen {k.Margen.ToString("P1", Cultura)}"),
            new("Ventas concretadas", k.CantidadVentas, FormatoValor.Entero, $"{k.Unidades:N0} unidades"),
            new("Ticket promedio", k.TicketPromedio, FormatoValor.Moneda),
        };

        #endregion

        #region 2. Ventas por medio de pago

        private static async Task<ResultadoReporte> VentasPorMedioPagoAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            var kpis = await KpisAsync(db, p, ct);
            var filas = await PorMedioAsync(db, p, ct);
            decimal total = filas.Sum(f => f.Facturado);
            filas.ForEach(f => f.Participacion = total <= 0 ? 0 : f.Facturado / total);
            var positivos = filas.Where(f => f.Facturado > 0).ToList();   // una torta no admite negativos

            return new ResultadoReporte
            {
                Titulo = "Ventas por medio de pago",
                Descripcion = Descripcion(p),
                Kpis = KpisVentas(kpis),
                Columnas = new()
                {
                    new(nameof(VentasMedioPagoDTO.MedioPago), "Medio de pago", FormatoValor.Texto, 150),
                    new(nameof(VentasMedioPagoDTO.CantidadVentas), "Ventas", FormatoValor.Entero, 60),
                    new(nameof(VentasMedioPagoDTO.Vendido), "Vendido", FormatoValor.Moneda),
                    new(nameof(VentasMedioPagoDTO.Devuelto), "Devuelto", FormatoValor.Moneda),
                    new(nameof(VentasMedioPagoDTO.Facturado), "Facturado", FormatoValor.Moneda),
                    new(nameof(VentasMedioPagoDTO.Participacion), "Participación", FormatoValor.Porcentaje, 70),
                    new(nameof(VentasMedioPagoDTO.TicketPromedio), "Ticket promedio", FormatoValor.Moneda),
                },
                Filas = filas,
                TipoFila = typeof(VentasMedioPagoDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Torta,
                        Titulo = "Participación en la facturación",
                        Etiquetas = positivos.Select(f => f.MedioPago).ToArray(),
                        Series = new() { new("Facturado", positivos.Select(f => (double)f.Facturado).ToArray()) },
                    },
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Barras,
                        Titulo = "Ticket promedio por medio de pago",
                        Etiquetas = filas.Select(f => f.MedioPago).ToArray(),
                        Series = new() { new("Ticket promedio", filas.Select(f => (double)f.TicketPromedio).ToArray()) },
                    },
                },
            };
        }

        #endregion

        #region 3. Ranking de productos

        private static async Task<ResultadoReporte> RankingProductosAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            // Ventas y, en negativo, devoluciones (UNION ALL), para que el orden y el tope se resuelvan sobre el neto.
            // Se resta a precio de lista porque así se suman las ventas.
            var detalles = Detalles(db, p)
                .Select(d => new
                {
                    d.LIB_ID, d.DV_Libro.LIB_Titulo, d.DV_Libro.LIB_Autor, Categoria = d.DV_Libro.LIB_Genero.GEN_Nombre,
                    Unidades = d.DV_Cantidad,
                    Recaudado = d.DV_Cantidad * d.DV_PrecioUnitario,
                    Cmv = d.DV_Cantidad * d.DV_CostoUnitario,
                })
                .Concat(DetallesDevueltos(db, p).Select(d => new
                {
                    d.DDV_DetalleVenta.LIB_ID, d.DDV_DetalleVenta.DV_Libro.LIB_Titulo, d.DDV_DetalleVenta.DV_Libro.LIB_Autor,
                    Categoria = d.DDV_DetalleVenta.DV_Libro.LIB_Genero.GEN_Nombre,
                    Unidades = -d.DDV_Cantidad,
                    Recaudado = -d.DDV_Cantidad * d.DDV_DetalleVenta.DV_PrecioUnitario,
                    Cmv = (d.DDV_Danados - d.DDV_Cantidad) * d.DDV_DetalleVenta.DV_CostoUnitario,
                }));

            // GROUP BY libro en SQL; ORDER BY + TOP N también en SQL.
            var agrupado = detalles
                .GroupBy(d => new { d.LIB_ID, d.LIB_Titulo, d.LIB_Autor, d.Categoria })
                .Select(g => new ReporteProductoRankingDTO
                {
                    LibroId = g.Key.LIB_ID,
                    Titulo = g.Key.LIB_Titulo,
                    Autor = g.Key.LIB_Autor,
                    Categoria = g.Key.Categoria,
                    Unidades = g.Sum(d => d.Unidades),
                    Recaudado = g.Sum(d => d.Recaudado),
                    CMV = g.Sum(d => d.Cmv),
                });

            var filas = await (p.Criterio == CriterioRanking.Unidades
                    ? agrupado.OrderByDescending(x => x.Unidades).ThenByDescending(x => x.Recaudado)
                    : agrupado.OrderByDescending(x => x.Recaudado).ThenByDescending(x => x.Unidades))
                .Take(p.TopN)
                .ToListAsync(ct);

            var totales = await detalles
                .GroupBy(_ => 1)
                .Select(g => new { Unidades = g.Sum(d => d.Unidades), Recaudado = g.Sum(d => d.Recaudado) })
                .FirstOrDefaultAsync(ct);
            int titulos = await Detalles(db, p).Select(d => d.LIB_ID).Distinct().CountAsync(ct);

            var porCategoria = await detalles
                .GroupBy(d => d.Categoria)
                .Select(g => new { Categoria = g.Key, Recaudado = g.Sum(d => d.Recaudado) })
                .Where(x => x.Recaudado > 0)   // una torta no admite negativos
                .OrderByDescending(x => x.Recaudado)
                .ToListAsync(ct);

            decimal totalRecaudado = totales?.Recaudado ?? 0;
            int totalUnidades = totales?.Unidades ?? 0;
            for (int i = 0; i < filas.Count; i++)
            {
                filas[i].Puesto = i + 1;
                filas[i].Participacion = p.Criterio == CriterioRanking.Unidades
                    ? (totalUnidades <= 0 ? 0 : (decimal)filas[i].Unidades / totalUnidades)
                    : (totalRecaudado <= 0 ? 0 : filas[i].Recaudado / totalRecaudado);
            }

            bool porUnidades = p.Criterio == CriterioRanking.Unidades;
            var top = filas.FirstOrDefault();
            return new ResultadoReporte
            {
                Titulo = $"Top {p.TopN} productos por {(porUnidades ? "unidades vendidas" : "recaudación")}",
                Descripcion = Descripcion(p),
                Kpis = new()
                {
                    new("Unidades vendidas", totalUnidades, FormatoValor.Entero),
                    new("Recaudado (precio de lista)", totalRecaudado, FormatoValor.Moneda),
                    new("Títulos vendidos", titulos, FormatoValor.Entero),
                    new($"Top {p.TopN}: participación", filas.Sum(f => f.Participacion), FormatoValor.Porcentaje,
                        top != null ? $"N° 1: {top.Titulo}" : null),
                },
                Columnas = new()
                {
                    new(nameof(ReporteProductoRankingDTO.Puesto), "#", FormatoValor.Entero, 30),
                    new(nameof(ReporteProductoRankingDTO.Titulo), "Título", FormatoValor.Texto, 220),
                    new(nameof(ReporteProductoRankingDTO.Autor), "Autor", FormatoValor.Texto, 130),
                    new(nameof(ReporteProductoRankingDTO.Categoria), "Categoría", FormatoValor.Texto, 100),
                    new(nameof(ReporteProductoRankingDTO.Unidades), "Unidades", FormatoValor.Entero, 60),
                    new(nameof(ReporteProductoRankingDTO.Recaudado), "Recaudado", FormatoValor.Moneda),
                    new(nameof(ReporteProductoRankingDTO.CMV), "CMV", FormatoValor.Moneda),
                    new(nameof(ReporteProductoRankingDTO.Ganancia), "Ganancia", FormatoValor.Moneda),
                    new(nameof(ReporteProductoRankingDTO.Margen), "Margen", FormatoValor.Porcentaje, 60),
                    new(nameof(ReporteProductoRankingDTO.Participacion), "Particip.", FormatoValor.Porcentaje, 60),
                },
                Filas = filas,
                TipoFila = typeof(ReporteProductoRankingDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.BarrasHorizontales,
                        Titulo = porUnidades ? "Unidades vendidas" : "Recaudación",
                        Etiquetas = filas.Select(f => Recortar(f.Titulo, 28)).ToArray(),
                        Series = new() { new(porUnidades ? "Unidades" : "Recaudado",
                            filas.Select(f => porUnidades ? f.Unidades : (double)f.Recaudado).ToArray()) },
                        FormatoValores = porUnidades ? FormatoValor.Entero : FormatoValor.Moneda,
                    },
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Torta,
                        Titulo = "Recaudación por categoría",
                        Etiquetas = porCategoria.Select(c => c.Categoria).ToArray(),
                        Series = new() { new("Recaudado", porCategoria.Select(c => (double)c.Recaudado).ToArray()) },
                    },
                },
            };
        }

        #endregion

        #region 4. Stock sin movimiento

        private static async Task<ResultadoReporte> StockSinMovimientoAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            DateTime desde = p.Desde.Date, hastaExclusivo = p.Hasta.Date.AddDays(1);
            var libros = db.Libros.AsNoTracking().Where(l => l.LIB_Activo && l.LIB_Stock > 0);
            if (p.GeneroId is int g) libros = libros.Where(l => l.GEN_ID == g);

            // NOT EXISTS + MAX correlacionados: una sola consulta SQL.
            var filas = await libros
                .Where(l => !db.DetallesVenta.Any(d => d.LIB_ID == l.LIB_ID && !d.DV_Venta.VEN_Anulada
                                                     && d.DV_Venta.VEN_Fecha >= desde && d.DV_Venta.VEN_Fecha < hastaExclusivo))
                .Select(l => new StockSinMovimientoDTO
                {
                    LibroId = l.LIB_ID,
                    Titulo = l.LIB_Titulo,
                    Categoria = l.LIB_Genero.GEN_Nombre,
                    Stock = l.LIB_Stock,
                    CostoUnitario = l.LIB_PrecioCosto,
                    UltimaVenta = db.DetallesVenta.Where(d => d.LIB_ID == l.LIB_ID && !d.DV_Venta.VEN_Anulada)
                                                  .Max(d => (DateTime?)d.DV_Venta.VEN_Fecha),
                })
                .OrderByDescending(x => x.Stock * x.CostoUnitario)
                .ToListAsync(ct);

            var top = filas.Take(10).ToList();
            return new ResultadoReporte
            {
                Titulo = "Stock sin movimiento (sin ventas en el período)",
                Descripcion = Descripcion(p, "Libros activos con stock"),
                Kpis = new()
                {
                    new("Títulos sin ventas", filas.Count, FormatoValor.Entero),
                    new("Unidades dormidas", filas.Sum(f => f.Stock), FormatoValor.Entero),
                    new("Capital inmovilizado", filas.Sum(f => f.CostoInmovilizado), FormatoValor.Moneda),
                    new("Nunca vendidos", filas.Count(f => f.UltimaVenta == null), FormatoValor.Entero),
                },
                Columnas = new()
                {
                    new(nameof(StockSinMovimientoDTO.Titulo), "Título", FormatoValor.Texto, 240),
                    new(nameof(StockSinMovimientoDTO.Categoria), "Categoría", FormatoValor.Texto, 110),
                    new(nameof(StockSinMovimientoDTO.Stock), "Stock", FormatoValor.Entero, 60),
                    new(nameof(StockSinMovimientoDTO.CostoUnitario), "Costo unit.", FormatoValor.Moneda),
                    new(nameof(StockSinMovimientoDTO.CostoInmovilizado), "Capital inmovilizado", FormatoValor.Moneda),
                    new(nameof(StockSinMovimientoDTO.UltimaVentaTexto), "Última venta", FormatoValor.Texto, 90),
                    new(nameof(StockSinMovimientoDTO.DiasSinVenta), "Días sin venta", FormatoValor.Entero, 70),
                },
                Filas = filas,
                TipoFila = typeof(StockSinMovimientoDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.BarrasHorizontales,
                        Titulo = "Mayor capital inmovilizado",
                        Etiquetas = top.Select(f => Recortar(f.Titulo, 28)).ToArray(),
                        Series = new() { new("Capital", top.Select(f => (double)f.CostoInmovilizado).ToArray()) },
                    },
                },
            };
        }

        #endregion

        #region 5. Valorización de stock

        private static async Task<ResultadoReporte> ValorizacionStockAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            var libros = db.Libros.AsNoTracking().Where(l => l.LIB_Activo && l.LIB_Stock > 0);
            if (p.GeneroId is int g) libros = libros.Where(l => l.GEN_ID == g);

            var filas = await libros
                .GroupBy(l => l.LIB_Genero.GEN_Nombre)
                .Select(grp => new ValorizacionStockDTO
                {
                    Categoria = grp.Key,
                    Titulos = grp.Count(),
                    Unidades = grp.Sum(l => l.LIB_Stock),
                    CostoTotal = grp.Sum(l => l.LIB_Stock * l.LIB_PrecioCosto),
                    ValorVenta = grp.Sum(l => l.LIB_Stock * l.LIB_PrecioVenta),
                })
                .OrderByDescending(x => x.CostoTotal)
                .ToListAsync(ct);

            decimal costo = filas.Sum(f => f.CostoTotal), venta = filas.Sum(f => f.ValorVenta);
            filas.ForEach(f => f.Participacion = costo == 0 ? 0 : f.CostoTotal / costo);

            return new ResultadoReporte
            {
                Titulo = "Valorización del stock actual",
                Descripcion = $"Stock al {DateTime.Now:dd/MM/yyyy HH:mm} · libros activos" + (p.GeneroId != null ? " · categoría filtrada" : ""),
                Kpis = new()
                {
                    new("Costo inmovilizado", costo, FormatoValor.Moneda, $"{filas.Sum(f => f.Unidades):N0} unidades"),
                    new("Valor potencial de venta", venta, FormatoValor.Moneda),
                    new("Ganancia potencial", venta - costo, FormatoValor.Moneda, venta == 0 ? null : $"Margen {((venta - costo) / venta).ToString("P1", Cultura)}"),
                    new("Títulos con stock", filas.Sum(f => f.Titulos), FormatoValor.Entero),
                },
                Columnas = new()
                {
                    new(nameof(ValorizacionStockDTO.Categoria), "Categoría", FormatoValor.Texto, 150),
                    new(nameof(ValorizacionStockDTO.Titulos), "Títulos", FormatoValor.Entero, 60),
                    new(nameof(ValorizacionStockDTO.Unidades), "Unidades", FormatoValor.Entero, 60),
                    new(nameof(ValorizacionStockDTO.CostoTotal), "Costo total", FormatoValor.Moneda),
                    new(nameof(ValorizacionStockDTO.ValorVenta), "Valor de venta", FormatoValor.Moneda),
                    new(nameof(ValorizacionStockDTO.GananciaPotencial), "Ganancia potencial", FormatoValor.Moneda),
                    new(nameof(ValorizacionStockDTO.Margen), "Margen", FormatoValor.Porcentaje, 60),
                    new(nameof(ValorizacionStockDTO.Participacion), "% del capital", FormatoValor.Porcentaje, 70),
                },
                Filas = filas,
                TipoFila = typeof(ValorizacionStockDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Torta,
                        Titulo = "Capital inmovilizado por categoría",
                        Etiquetas = filas.Select(f => f.Categoria).ToArray(),
                        Series = new() { new("Costo", filas.Select(f => (double)f.CostoTotal).ToArray()) },
                    },
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Barras,
                        Titulo = "Costo vs. valor de venta",
                        Etiquetas = filas.Select(f => f.Categoria).ToArray(),
                        Series = new()
                        {
                            new("Costo", filas.Select(f => (double)f.CostoTotal).ToArray()),
                            new("Valor de venta", filas.Select(f => (double)f.ValorVenta).ToArray()),
                        },
                    },
                },
            };
        }

        #endregion

        #region 6. Mejores clientes

        /// <summary>Quién debe y cuánto, hoy: no depende del período. Incluye a los clientes dados de baja con saldo.</summary>
        private static async Task<ResultadoReporte> CuentasCorrientesAsync(Libreria db, CancellationToken ct)
        {
            var saldos = await CuentaCorrienteService.SaldosAsync(db, db.Clientes, ct);
            var conSaldo = saldos.Where(s => s.Value != 0m).Select(s => s.Key).ToList();
            var compras = await CuentaCorrienteService.PagosFiados(db)
                .GroupBy(x => x.PAG_Venta.CLI_ID).Select(g => new { g.Key, Fecha = g.Max(x => x.PAG_Venta.VEN_Fecha) }).ToDictionaryAsync(x => x.Key, x => x.Fecha, ct);
            var cobros = await db.CobrosCuenta.Where(c => !c.COB_Anulado)
                .GroupBy(c => c.CLI_ID).Select(g => new { g.Key, Fecha = g.Max(c => c.COB_Fecha) }).ToDictionaryAsync(x => x.Key, x => x.Fecha, ct);

            var clientes = await db.Clientes.AsNoTracking().Where(c => conSaldo.Contains(c.CLI_ID))
                .Select(c => new { c.CLI_ID, c.CLI_Persona.PER_Nombre, c.CLI_Documento, c.CLI_LimiteCredito }).ToListAsync(ct);
            var filas = clientes
                .Select(c => new CuentaCorrienteReporteDTO
                {
                    Cliente = c.PER_Nombre,
                    Documento = c.CLI_Documento,
                    Limite = c.CLI_LimiteCredito,
                    Saldo = saldos[c.CLI_ID],
                    UltimaCompra = compras.TryGetValue(c.CLI_ID, out var compra) ? compra : null,
                    UltimoCobro = cobros.TryGetValue(c.CLI_ID, out var cobro) ? cobro : null,
                })
                .OrderByDescending(f => f.Saldo).ThenBy(f => f.Cliente)
                .ToList();

            var deudores = filas.Where(f => f.Saldo > 0m).ToList();
            var mayores = deudores.Take(10).ToList();
            decimal deuda = deudores.Sum(f => f.Saldo);
            return new ResultadoReporte
            {
                Titulo = "Cuentas corrientes",
                Descripcion = $"Saldos al {DateTime.Now:dd/MM/yyyy HH:mm} · clientes con saldo distinto de cero",
                Kpis = new()
                {
                    new("Total adeudado", deuda, FormatoValor.Moneda, $"{deudores.Count:N0} cliente(s) con deuda"),
                    new("Saldo a favor de clientes", -filas.Where(f => f.Saldo < 0m).Sum(f => f.Saldo), FormatoValor.Moneda),
                    new("Mayor deuda", mayores.FirstOrDefault()?.Saldo ?? 0m, FormatoValor.Moneda, mayores.FirstOrDefault()?.Cliente),
                    new("Deuda promedio", deudores.Count == 0 ? 0m : deuda / deudores.Count, FormatoValor.Moneda),
                },
                Columnas = new()
                {
                    new(nameof(CuentaCorrienteReporteDTO.Cliente), "Cliente", FormatoValor.Texto, 200),
                    new(nameof(CuentaCorrienteReporteDTO.Documento), "Documento", FormatoValor.Texto, 90),
                    new(nameof(CuentaCorrienteReporteDTO.Limite), "Límite", FormatoValor.Moneda),
                    new(nameof(CuentaCorrienteReporteDTO.Saldo), "Saldo", FormatoValor.Moneda),
                    new(nameof(CuentaCorrienteReporteDTO.Disponible), "Disponible", FormatoValor.Moneda),
                    new(nameof(CuentaCorrienteReporteDTO.UltimaCompra), "Última compra", FormatoValor.Fecha, 90),
                    new(nameof(CuentaCorrienteReporteDTO.UltimoCobro), "Último cobro", FormatoValor.Fecha, 90),
                },
                Filas = filas,
                TipoFila = typeof(CuentaCorrienteReporteDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.BarrasHorizontales,
                        Titulo = "Mayores deudas",
                        Etiquetas = mayores.Select(f => f.Cliente).ToArray(),
                        Series = new() { new("Saldo", mayores.Select(f => (double)f.Saldo).ToArray()) },
                    },
                },
            };
        }

        private static async Task<ResultadoReporte> MejoresClientesAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            var ventas = ImportesVentas(db, p);
            var devoluciones = ImportesDevoluciones(db, p);
            if (p.ExcluirConsumidorFinal)
            {
                ventas = ventas.Where(v => !v.Venta.VEN_Cliente.CLI_ConsumidorFinal);
                devoluciones = devoluciones.Where(d => !d.Devolucion.DEV_Venta.VEN_Cliente.CLI_ConsumidorFinal);
            }

            // Compras y, en negativo, devoluciones (UNION ALL), para ordenar por el neto. Compras y fechas cuentan sólo ventas.
            var movimientos = ventas
                .Select(v => new
                {
                    v.Venta.CLI_ID, v.Venta.VEN_Cliente.CLI_Persona.PER_Nombre, v.Venta.VEN_Cliente.CLI_Documento,
                    EsCompra = 1, Vendido = v.Importe, Neto = v.Importe, Fecha = v.Venta.VEN_Fecha,
                })
                .Concat(devoluciones.Select(d => new
                {
                    d.Devolucion.DEV_Venta.CLI_ID, d.Devolucion.DEV_Venta.VEN_Cliente.CLI_Persona.PER_Nombre,
                    d.Devolucion.DEV_Venta.VEN_Cliente.CLI_Documento,
                    EsCompra = 0, Vendido = d.Importe - d.Importe, Neto = -d.Importe, Fecha = d.Devolucion.DEV_Fecha,
                }));

            var filas = await movimientos
                .GroupBy(m => new { m.CLI_ID, m.PER_Nombre, m.CLI_Documento })
                .Select(g => new ClienteRankingDTO
                {
                    ClienteId = g.Key.CLI_ID,
                    Cliente = g.Key.PER_Nombre,
                    Documento = g.Key.CLI_Documento,
                    Compras = g.Sum(m => m.EsCompra),
                    Vendido = g.Sum(m => m.Vendido),
                    Total = g.Sum(m => m.Neto),
                    PrimeraCompra = g.Min(m => m.EsCompra == 1 ? (DateTime?)m.Fecha : null),
                    UltimaCompra = g.Max(m => m.EsCompra == 1 ? (DateTime?)m.Fecha : null),
                })
                .OrderByDescending(x => x.Total)
                .Take(p.TopN)
                .ToListAsync(ct);

            var totales = await ventas
                .GroupBy(_ => 1)
                .Select(g => new { Vendido = g.Sum(v => v.Importe), Ventas = g.Count(), Clientes = g.Select(v => v.Venta.CLI_ID).Distinct().Count() })
                .FirstOrDefaultAsync(ct);
            decimal devuelto = await devoluciones.SumAsync(d => (decimal?)d.Importe, ct) ?? 0;

            decimal meses = Math.Max(1m, (decimal)(p.Hasta.Date - p.Desde.Date).TotalDays / 30.4m);
            decimal total = (totales?.Vendido ?? 0) - devuelto;
            for (int i = 0; i < filas.Count; i++)
            {
                filas[i].Puesto = i + 1;
                filas[i].ComprasPorMes = Math.Round(filas[i].Compras / meses, 1);
                filas[i].Participacion = total <= 0 ? 0 : filas[i].Total / total;
            }

            return new ResultadoReporte
            {
                Titulo = $"Top {p.TopN} clientes por volumen de compra",
                Descripcion = Descripcion(p, p.ExcluirConsumidorFinal ? "Sin Consumidor Final" : "Incluye Consumidor Final"),
                Kpis = new()
                {
                    new("Clientes con compras", totales?.Clientes ?? 0, FormatoValor.Entero),
                    new("Total comprado", total, FormatoValor.Moneda, $"{totales?.Ventas ?? 0:N0} compras"),
                    new("Ticket promedio", (totales?.Ventas ?? 0) == 0 ? 0 : totales!.Vendido / totales.Ventas, FormatoValor.Moneda),
                    new($"Top {p.TopN}: participación", filas.Sum(f => f.Participacion), FormatoValor.Porcentaje),
                },
                Columnas = new()
                {
                    new(nameof(ClienteRankingDTO.Puesto), "#", FormatoValor.Entero, 30),
                    new(nameof(ClienteRankingDTO.Cliente), "Cliente", FormatoValor.Texto, 200),
                    new(nameof(ClienteRankingDTO.Documento), "Documento", FormatoValor.Texto, 90),
                    new(nameof(ClienteRankingDTO.Compras), "Compras", FormatoValor.Entero, 60),
                    new(nameof(ClienteRankingDTO.ComprasPorMes), "Compras/mes", FormatoValor.Decimal, 70),
                    new(nameof(ClienteRankingDTO.Total), "Total", FormatoValor.Moneda),
                    new(nameof(ClienteRankingDTO.TicketPromedio), "Ticket prom.", FormatoValor.Moneda),
                    new(nameof(ClienteRankingDTO.UltimaCompra), "Última compra", FormatoValor.Fecha, 90),
                    new(nameof(ClienteRankingDTO.Participacion), "Particip.", FormatoValor.Porcentaje, 60),
                },
                Filas = filas,
                TipoFila = typeof(ClienteRankingDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.BarrasHorizontales,
                        Titulo = "Total comprado",
                        Etiquetas = filas.Take(10).Select(f => Recortar(f.Cliente, 28)).ToArray(),
                        Series = new() { new("Total", filas.Take(10).Select(f => (double)f.Total).ToArray()) },
                    },
                },
            };
        }

        #endregion

        #region 7. Compras por proveedor y 8. Órdenes de reposición

        private static IQueryable<OrdenReposicion> Ordenes(Libreria db, ParametrosReporte p)
        {
            DateTime desde = p.Desde.Date, hastaExclusivo = p.Hasta.Date.AddDays(1);
            var q = db.OrdenesReposicion.AsNoTracking().Where(o => o.OR_Fecha >= desde && o.OR_Fecha < hastaExclusivo);
            if (p.ProveedorId is int prov) q = q.Where(o => o.OR_PROV_ID == prov);
            return q;
        }

        private static async Task<ResultadoReporte> ComprasPorProveedorAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            // Cada dato (órdenes, ítems, entregas, devoluciones, facturas y plazos) se lee aparte y se combina por proveedor.
            var porOrden = await Ordenes(db, p)
                .GroupBy(o => new { o.OR_PROV_ID, Nombre = o.OR_Proveedor.PROV_Empresa != "" ? o.OR_Proveedor.PROV_Empresa : o.OR_Proveedor.PER_Proveedor.PER_Nombre })
                .Select(g => new ComprasProveedorDTO
                {
                    ProveedorId = g.Key.OR_PROV_ID,
                    Proveedor = g.Key.Nombre,
                    PlazoCargado = g.Max(o => o.OR_Proveedor.PROV_PlazoEntregaDias),
                    Ordenes = g.Count(),
                    Recibidas = g.Count(o => o.OR_Estado == EstadoOrden.Recibida),
                    Canceladas = g.Count(o => o.OR_Estado == EstadoOrden.Cancelada),
                    Activas = g.Count(o => EstadoOrden.Activos.Contains(o.OR_Estado)),
                    RecibidasConFecha = g.Count(o => o.OR_Estado == EstadoOrden.Recibida && o.OR_FechaPrometidaOriginal != null),
                    // Cerrada con faltante no es cumplir, aunque se haya cerrado antes de la fecha.
                    RecibidasEnFecha = g.Count(o => o.OR_Estado == EstadoOrden.Recibida && o.OR_MotivoCierre == null
                        && o.OR_FechaRecepcion!.Value.Date <= o.OR_FechaPrometidaOriginal),
                })
                .ToListAsync(ct);

            var ordenesIds = Ordenes(db, p).Where(o => o.OR_Estado != EstadoOrden.Cancelada).Select(o => o.OR_ID);
            var porDetalle = await db.DetallesOrdenReposicion.AsNoTracking()
                .Where(d => ordenesIds.Contains(d.OR_ID))
                .GroupBy(d => d.DOR_Orden.OR_PROV_ID)
                .Select(g => new
                {
                    ProveedorId = g.Key,
                    Pedidas = g.Sum(d => d.DOR_CantidadPedida),
                    PedidasDeRecibidas = g.Where(d => d.DOR_Orden.OR_Estado == EstadoOrden.Recibida).Sum(d => d.DOR_CantidadPedida),
                    Estimado = g.Sum(d => d.DOR_CantidadPedida * d.DOR_CostoUnitario),
                })
                .ToDictionaryAsync(x => x.ProveedorId, ct);

            // Lo recibido sale de cada entrega, a su costo.
            var porEntrega = await db.DetallesRecepcion.AsNoTracking()
                .Where(d => ordenesIds.Contains(d.DRE_Recepcion.OR_ID) && !d.DRE_Recepcion.REC_Anulada)
                .GroupBy(d => d.DRE_Recepcion.REC_Orden.OR_PROV_ID)
                .Select(g => new
                {
                    ProveedorId = g.Key,
                    Unidades = g.Sum(d => d.DRE_Cantidad),
                    UnidadesDeRecibidas = g.Where(d => d.DRE_Recepcion.REC_Orden.OR_Estado == EstadoOrden.Recibida).Sum(d => d.DRE_Cantidad),
                    Monto = g.Sum(d => d.DRE_Cantidad * d.DRE_Costo),
                })
                .ToDictionaryAsync(x => x.ProveedorId, ct);

            // Lo devuelto de esas mismas entregas, aunque después lo haya repuesto o rechazado: muestra cuánto vino mal.
            var devuelto = await db.DetallesDevolucionProveedor.AsNoTracking()
                .Where(d => ordenesIds.Contains(d.DDP_Recibido.DRE_Recepcion.OR_ID) && d.DDP_Devolucion.DPR_Estado != EstadoDevolucionProveedor.Anulada)
                .GroupBy(d => d.DDP_Devolucion.PROV_ID)
                .Select(g => new { ProveedorId = g.Key, Unidades = g.Sum(d => d.DDP_Cantidad), Monto = g.Sum(d => d.DDP_Cantidad * d.DDP_Recibido.DRE_Costo) })
                .ToDictionaryAsync(x => x.ProveedorId, ct);

            // Una factura puede cubrir varias entregas: se compara entera, aunque alguna sea de una orden de otro período.
            var facturas = await db.FacturasProveedor.AsNoTracking()
                .Where(f => !f.FAP_Anulada && f.FAP_Entregas.Any(e => ordenesIds.Contains(e.EFA_Recepcion.OR_ID)))
                .Select(f => new
                {
                    f.PROV_ID, f.FAP_Total, f.FAP_OtrosImportes,
                    Recibido = f.FAP_Entregas.SelectMany(e => e.EFA_Recepcion.REC_Detalles).Sum(d => (decimal?)(d.DRE_Cantidad * d.DRE_Costo)) ?? 0m,
                })
                .ToListAsync(ct);
            var conDiferencia = facturas.Where(f => FacturaProveedor.Diferencia(f.FAP_Total, f.FAP_OtrosImportes, f.Recibido) != 0)
                .GroupBy(f => f.PROV_ID).ToDictionary(g => g.Key, g => g.Count());
            var plazos = await PlazosProveedor.MedirAsync(db, p.ProveedorId, ct);

            foreach (var f in porOrden)
            {
                f.PlazoReal = plazos.GetValueOrDefault(f.ProveedorId)?.Dias;
                f.FacturasConDiferencia = conDiferencia.GetValueOrDefault(f.ProveedorId);
                if (!porDetalle.TryGetValue(f.ProveedorId, out var d)) continue;
                f.UnidadesPedidas = d.Pedidas;
                f.MontoEstimado = d.Estimado;
                if (!porEntrega.TryGetValue(f.ProveedorId, out var e)) continue;
                f.UnidadesRecibidas = e.Unidades;
                f.MontoRecibido = e.Monto;
                if (devuelto.TryGetValue(f.ProveedorId, out var v)) (f.UnidadesDevueltas, f.MontoDevuelto) = (v.Unidades, v.Monto);
                // Sólo órdenes ya cerradas: a una recibida en parte todavía le puede llegar el resto.
                f.Cumplimiento = d.PedidasDeRecibidas == 0 ? 0 : (decimal)e.UnidadesDeRecibidas / d.PedidasDeRecibidas;
            }
            var filas = porOrden.OrderByDescending(f => f.MontoRecibido).ThenByDescending(f => f.MontoEstimado).ToList();

            return new ResultadoReporte
            {
                Titulo = "Compras por proveedor",
                Descripcion = Descripcion(p, "Órdenes emitidas en el período"),
                Kpis = new()
                {
                    new("Órdenes emitidas", filas.Sum(f => f.Ordenes), FormatoValor.Entero, $"{filas.Sum(f => f.Activas)} activas"),
                    new("Órdenes recibidas", filas.Sum(f => f.Recibidas), FormatoValor.Entero, $"{filas.Sum(f => f.Canceladas)} canceladas"),
                    new("Monto comprado (recibido)", filas.Sum(f => f.MontoRecibido), FormatoValor.Moneda,
                        $"Estimado {filas.Sum(f => f.MontoEstimado).ToString("C0", Cultura)}"),
                    new("Proveedores", filas.Count, FormatoValor.Entero),
                },
                Columnas = new()
                {
                    new(nameof(ComprasProveedorDTO.Proveedor), "Proveedor", FormatoValor.Texto, 155),
                    new(nameof(ComprasProveedorDTO.Ordenes), "Órdenes", FormatoValor.Entero, 72),
                    new(nameof(ComprasProveedorDTO.Recibidas), "Recibidas", FormatoValor.Entero, 82),
                    new(nameof(ComprasProveedorDTO.Activas), "Activas", FormatoValor.Entero, 66),
                    new(nameof(ComprasProveedorDTO.Canceladas), "Canceladas", FormatoValor.Entero, 94),
                    new(nameof(ComprasProveedorDTO.UnidadesPedidas), "Unid. pedidas", FormatoValor.Entero, 72),
                    new(nameof(ComprasProveedorDTO.UnidadesRecibidas), "Unid. recibidas", FormatoValor.Entero, 78),
                    new(nameof(ComprasProveedorDTO.UnidadesDevueltas), "Unid. devueltas", FormatoValor.Entero, 82),
                    new(nameof(ComprasProveedorDTO.MontoEstimado), "Monto estimado", FormatoValor.Moneda, 112),
                    new(nameof(ComprasProveedorDTO.MontoRecibido), "Monto recibido", FormatoValor.Moneda, 112),
                    new(nameof(ComprasProveedorDTO.MontoDevuelto), "Monto devuelto", FormatoValor.Moneda, 100),
                    new(nameof(ComprasProveedorDTO.Cumplimiento), "Cumplim.", FormatoValor.Porcentaje, 80),
                    new(nameof(ComprasProveedorDTO.ATiempo), "A tiempo", FormatoValor.Porcentaje, 76),
                    new(nameof(ComprasProveedorDTO.PlazoCargado), "Plazo cargado", FormatoValor.Entero, 73),
                    new(nameof(ComprasProveedorDTO.PlazoReal), "Plazo real", FormatoValor.Entero, 60),
                    new(nameof(ComprasProveedorDTO.FacturasConDiferencia), "Fact. con dif.", FormatoValor.Entero, 76),
                },
                Filas = filas,
                TipoFila = typeof(ComprasProveedorDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Barras,
                        Titulo = "Monto estimado vs. recibido",
                        Etiquetas = filas.Take(10).Select(f => Recortar(f.Proveedor, 18)).ToArray(),
                        Series = new()
                        {
                            new("Estimado", filas.Take(10).Select(f => (double)f.MontoEstimado).ToArray()),
                            new("Recibido", filas.Take(10).Select(f => (double)f.MontoRecibido).ToArray()),
                        },
                    },
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Torta,
                        Titulo = "Órdenes por estado",
                        Etiquetas = new[] { "Recibidas", "Activas", "Canceladas" },
                        Series = new() { new("Órdenes", new double[] { filas.Sum(f => f.Recibidas), filas.Sum(f => f.Activas), filas.Sum(f => f.Canceladas) }) },
                        FormatoValores = FormatoValor.Entero,
                    },
                },
            };
        }

        private static async Task<ResultadoReporte> OrdenesReposicionAsync(Libreria db, ParametrosReporte p, CancellationToken ct)
        {
            var filas = await Ordenes(db, p)
                .OrderByDescending(o => o.OR_Fecha)
                .Select(o => new OrdenReporteDTO
                {
                    OrdenId = o.OR_ID,
                    Fecha = o.OR_Fecha,
                    Proveedor = o.OR_Proveedor.PROV_Empresa != "" ? o.OR_Proveedor.PROV_Empresa : o.OR_Proveedor.PER_Proveedor.PER_Nombre,
                    EstadoCodigo = o.OR_Estado,
                    Items = o.OR_Detalles.Count(),
                    UnidadesPedidas = o.OR_Detalles.Sum(d => (int?)d.DOR_CantidadPedida) ?? 0,
                    UnidadesRecibidas = o.OR_Recepciones.Where(r => !r.REC_Anulada).SelectMany(r => r.REC_Detalles).Sum(d => (int?)d.DRE_Cantidad) ?? 0,
                    MontoEstimado = o.OR_Detalles.Sum(d => (decimal?)(d.DOR_CantidadPedida * d.DOR_CostoUnitario)) ?? 0m,
                    MontoRecibido = o.OR_Recepciones.Where(r => !r.REC_Anulada).SelectMany(r => r.REC_Detalles).Sum(d => (decimal?)(d.DRE_Cantidad * d.DRE_Costo)) ?? 0m,
                    FechaRecepcion = o.OR_FechaRecepcion,
                })
                .ToListAsync(ct);

            var porEstado = filas.GroupBy(f => f.Estado).Select(g => (Estado: g.Key, Cantidad: g.Count())).ToList();
            return new ResultadoReporte
            {
                Titulo = "Órdenes de reposición emitidas",
                Descripcion = Descripcion(p),
                Kpis = new()
                {
                    new("Órdenes", filas.Count, FormatoValor.Entero),
                    new("Unidades pedidas", filas.Sum(f => f.UnidadesPedidas), FormatoValor.Entero, $"{filas.Sum(f => f.UnidadesRecibidas):N0} recibidas"),
                    new("Monto estimado", filas.Where(f => f.EstadoCodigo != EstadoOrden.Cancelada).Sum(f => f.MontoEstimado), FormatoValor.Moneda),
                    new("Monto recibido", filas.Sum(f => f.MontoRecibido), FormatoValor.Moneda),
                },
                Columnas = new()
                {
                    new(nameof(OrdenReporteDTO.Numero), "N° orden", FormatoValor.Texto, 80),
                    new(nameof(OrdenReporteDTO.Fecha), "Emisión", FormatoValor.Fecha, 80),
                    new(nameof(OrdenReporteDTO.Proveedor), "Proveedor", FormatoValor.Texto, 180),
                    new(nameof(OrdenReporteDTO.Estado), "Estado", FormatoValor.Texto, 110),
                    new(nameof(OrdenReporteDTO.Items), "Ítems", FormatoValor.Entero, 50),
                    new(nameof(OrdenReporteDTO.UnidadesPedidas), "Unid. pedidas", FormatoValor.Entero, 70),
                    new(nameof(OrdenReporteDTO.UnidadesRecibidas), "Unid. recibidas", FormatoValor.Entero, 70),
                    new(nameof(OrdenReporteDTO.MontoEstimado), "Monto estimado", FormatoValor.Moneda),
                    new(nameof(OrdenReporteDTO.MontoRecibido), "Monto recibido", FormatoValor.Moneda),
                    new(nameof(OrdenReporteDTO.FechaRecepcion), "Recepción", FormatoValor.Fecha, 80),
                },
                Filas = filas,
                TipoFila = typeof(OrdenReporteDTO),
                Graficos = new()
                {
                    new GraficoReporte
                    {
                        Tipo = TipoGrafico.Torta,
                        Titulo = "Órdenes por estado",
                        Etiquetas = porEstado.Select(e => e.Estado).ToArray(),
                        Series = new() { new("Órdenes", porEstado.Select(e => (double)e.Cantidad).ToArray()) },
                        FormatoValores = FormatoValor.Entero,
                    },
                },
            };
        }

        #endregion

        #region Helpers

        private static string Descripcion(ParametrosReporte p, string? extra = null) =>
            $"Período {p.Desde:dd/MM/yyyy} al {p.Hasta:dd/MM/yyyy}"
            + (string.IsNullOrWhiteSpace(p.DescripcionFiltros) ? "" : $" · {p.DescripcionFiltros}")
            + (extra != null ? $" · {extra}" : "");

        private static string Recortar(string texto, int max) => texto.Length <= max ? texto : texto[..(max - 1)] + "…";

        #endregion
    }
}
