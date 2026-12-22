using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using System;
using System.Collections.Generic;
using System.Text;

namespace Controladora
{
    /// <summary>
    /// Consultas de ventas. Cada método usa un DbContext propio, de vida corta y sin tracking:
    /// son lecturas para mostrar en pantalla, no hace falta que EF siga los cambios.
    /// Todas proyectan a DTO con Select(): EF arma un único SELECT con los JOIN necesarios (sin N+1)
    /// y trae sólo las columnas que se muestran.
    /// La escritura (alta y anulación) vive en <see cref="FacadeVentas"/> porque necesita transacción.
    /// </summary>
    public sealed class ControladoraVentas
    {
        private static readonly Lazy<ControladoraVentas> instancia = new(() => new ControladoraVentas());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static ControladoraVentas Instancia => instancia.Value;

        private ControladoraVentas() { }

        /// <summary>
        /// Devuelve una página del listado más las métricas de todo el período filtrado.
        /// Filtros, orden, conteo, agregados y paginado se resuelven en SQL.
        /// </summary>
        /// <param name="tamañoPagina">null = sin paginar (para exportar).</param>
        public async Task<PaginaVentas> BuscarVentasAsync(FiltroVentas filtro, int pagina, int? tamañoPagina, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var sinPeriodo = AplicarFiltro(db.Ventas.AsNoTracking(), filtro);
            var query = EnPeriodo(sinPeriodo, filtro);

            // Una sola consulta agregada para las métricas (GROUP BY constante → un único SELECT con COUNT/SUM).
            var metricas = await query
                .GroupBy(_ => 1)
                .Select(g => new MetricasVentas
                {
                    CantidadCompletadas = g.Count(v => !v.VEN_Anulada),
                    CantidadAnuladas = g.Count(v => v.VEN_Anulada),
                    TotalVendido = g.Where(v => !v.VEN_Anulada).Sum(v => (decimal?)v.VEN_Total) ?? 0m,
                })
                .FirstOrDefaultAsync(ct) ?? new MetricasVentas();
            if (filtro.MetodoPagoId is int medio)   // de una venta combinada, sólo lo que se cobró con ese medio
                metricas.TotalVendido = await query.Where(v => !v.VEN_Anulada).SelectMany(v => v.VEN_Pagos)
                    .Where(p => p.MP_ID == medio).SumAsync(p => (decimal?)p.PAG_Monto, ct) ?? 0m;
            var devoluciones = DevolucionesEnPeriodo(sinPeriodo, filtro);
            metricas.TotalDevuelto = await DevueltoAsync(devoluciones, filtro, ct);
            metricas.TotalFiado = await FiadoAsync(query, devoluciones, filtro, ct);

            var ordenada = query.OrderByDescending(v => v.VEN_Fecha).ThenByDescending(v => v.VEN_ID);
            var paginada = tamañoPagina is int tam
                ? ordenada.Skip(Math.Max(0, pagina - 1) * tam).Take(tam)
                : ordenada;

            var ventas = await paginada
                .Select(v => new VentaDTO
                {
                    VENDTO_ID = v.VEN_ID,
                    Fecha = v.VEN_Fecha,
                    Cliente = v.VEN_Cliente.CLI_Persona.PER_Nombre,
                    Medios = v.VEN_Pagos.OrderBy(p => p.PAG_ID).Select(p => p.PAG_MetodoPago.MP_Nombre).ToList(),
                    TotalVenta = v.VEN_Total,
                    Anulada = v.VEN_Anulada,
                    Devuelto = v.VEN_Devoluciones.Where(d => !d.DEV_Anulada).Sum(d => (decimal?)d.DEV_Total) ?? 0m,
                    TieneDevoluciones = v.VEN_Devoluciones.Any(d => !d.DEV_Anulada),
                    DevueltaCompleta = v.VEN_Devoluciones.Any(d => !d.DEV_Anulada)
                        && v.VEN_Detalles.Sum(d => d.DV_Cantidad) ==
                           (v.VEN_Devoluciones.Where(d => !d.DEV_Anulada).SelectMany(d => d.DEV_Detalles).Sum(d => (int?)d.DDV_Cantidad) ?? 0),
                    Usuario = v.VEN_Usuario,
                    MotivoAnulacion = v.VEN_MotivoAnulacion,
                })
                .ToListAsync(ct);

            return new PaginaVentas
            {
                Ventas = ventas,
                TotalRegistros = metricas.CantidadCompletadas + metricas.CantidadAnuladas,
                Metricas = metricas,
            };
        }

        /// <summary>
        /// Devoluciones vigentes del período, sobre ventas que cumplen los demás filtros: el período se compara con la fecha
        /// de la devolución, no con la de la venta.
        /// </summary>
        private static IQueryable<Devolucion> DevolucionesEnPeriodo(IQueryable<Venta> ventas, FiltroVentas filtro)
        {
            var devoluciones = ventas.SelectMany(v => v.VEN_Devoluciones).Where(d => !d.DEV_Anulada);
            if (filtro.Desde is DateTime desde)
                devoluciones = devoluciones.Where(d => d.DEV_Fecha >= desde.Date);
            if (filtro.Hasta is DateTime hasta)
            {
                var hastaExclusivo = hasta.Date.AddDays(1);
                devoluciones = devoluciones.Where(d => d.DEV_Fecha < hastaExclusivo);
            }
            return devoluciones;
        }

        /// <summary>Con filtro por medio, sólo lo que se reintegró por ese medio.</summary>
        private static async Task<decimal> DevueltoAsync(IQueryable<Devolucion> devoluciones, FiltroVentas filtro, CancellationToken ct)
        {
            if (filtro.MetodoPagoId is int medio)
                return await devoluciones.SelectMany(d => d.DEV_Reintegros).Where(r => r.RDV_Pago.MP_ID == medio)
                    .SumAsync(r => (decimal?)r.RDV_Monto, ct) ?? 0m;
            return await devoluciones.SumAsync(d => (decimal?)d.DEV_Total, ct) ?? 0m;
        }

        /// <summary>Lo vendido con cuenta corriente menos lo devuelto a ella. Con filtro por otro medio, cero.</summary>
        private static async Task<decimal> FiadoAsync(IQueryable<Venta> ventas, IQueryable<Devolucion> devoluciones, FiltroVentas filtro, CancellationToken ct)
        {
            var pagos = ventas.Where(v => !v.VEN_Anulada).SelectMany(v => v.VEN_Pagos)
                .Where(p => p.PAG_MetodoPago.MP_Tipo == TipoMedioPago.CuentaCorriente);
            var reintegros = devoluciones.SelectMany(d => d.DEV_Reintegros)
                .Where(r => r.RDV_Pago.PAG_MetodoPago.MP_Tipo == TipoMedioPago.CuentaCorriente);
            if (filtro.MetodoPagoId is int medio)
            {
                pagos = pagos.Where(p => p.MP_ID == medio);
                reintegros = reintegros.Where(r => r.RDV_Pago.MP_ID == medio);
            }
            return (await pagos.SumAsync(p => (decimal?)p.PAG_Monto, ct) ?? 0m) - (await reintegros.SumAsync(r => (decimal?)r.RDV_Monto, ct) ?? 0m);
        }

        private static IQueryable<Venta> EnPeriodo(IQueryable<Venta> query, FiltroVentas filtro)
        {
            if (filtro.Desde is DateTime desde)
                query = query.Where(v => v.VEN_Fecha >= desde.Date);

            if (filtro.Hasta is DateTime hasta)
            {
                var hastaExclusivo = hasta.Date.AddDays(1);  // incluye todo el día "hasta"
                query = query.Where(v => v.VEN_Fecha < hastaExclusivo);
            }
            return query;
        }

        /// <summary>Todos los filtros menos el período (ver <see cref="EnPeriodo"/>).</summary>
        private static IQueryable<Venta> AplicarFiltro(IQueryable<Venta> query, FiltroVentas filtro)
        {
            // El número de comprobante identifica una venta: si viene, los demás filtros igual se combinan.
            if (filtro.NumeroComprobante is int numero)
                query = query.Where(v => v.VEN_ID == numero);

            if (!string.IsNullOrWhiteSpace(filtro.Cliente))
            {
                string texto = filtro.Cliente.Trim();
                // Se traduce a LIKE '%texto%' en SQL Server (la intercalación por defecto ya ignora mayúsculas).
                query = query.Where(v => v.VEN_Cliente.CLI_Persona.PER_Nombre.Contains(texto)
                                      || v.VEN_Cliente.CLI_Persona.PER_DNI.ToString().Contains(texto)
                                      || (v.VEN_Cliente.CLI_Documento != null && v.VEN_Cliente.CLI_Documento.Contains(texto)));
            }

            if (filtro.MetodoPagoId is int metodoId)
                query = query.Where(v => v.VEN_Pagos.Any(p => p.MP_ID == metodoId));

            query = filtro.Estado switch
            {
                EstadoVentaFiltro.Completadas => query.Where(v => !v.VEN_Anulada),
                EstadoVentaFiltro.Anuladas => query.Where(v => v.VEN_Anulada),
                EstadoVentaFiltro.ConDevoluciones => query.Where(v => v.VEN_Devoluciones.Any(d => !d.DEV_Anulada)),
                _ => query,
            };

            return query;
        }

        /// <summary>Interpreta "TK-000123", "000123" o "123". Devuelve null si no hay un número válido.</summary>
        public static int? ParsearComprobante(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            var digitos = new string(texto.Where(char.IsDigit).ToArray());
            return int.TryParse(digitos, out int numero) && numero > 0 ? numero : null;
        }

        public async Task<TicketVentaDTO?> GenerarTicketAsync(int ventaId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.Ventas.AsNoTracking()
                .Where(v => v.VEN_ID == ventaId)
                .Select(v => new TicketVentaDTO
                {
                    NumeroVenta = v.VEN_ID,
                    Fecha = v.VEN_Fecha,
                    Cliente = v.VEN_Cliente.CLI_Persona.PER_Nombre,
                    Pagos = v.VEN_Pagos.OrderBy(p => p.PAG_ID)
                        .Select(p => new ImporteMedioDTO(p.PAG_MetodoPago.MP_Nombre, p.PAG_Monto)).ToList(),
                    Subtotal = v.VEN_Subtotal,
                    Descuento = v.VEN_Descuento,
                    AjusteMedioPago = v.VEN_AjusteMedioPago,
                    IVA = v.VEN_IVA,
                    Total = v.VEN_Total,
                    // Lo entregado en efectivo; con otro medio se cobra el importe exacto.
                    Recibido = v.VEN_Pagos.Where(p => p.PAG_MetodoPago.MP_Tipo == TipoMedioPago.Efectivo).Sum(p => (decimal?)p.PAG_Recibido) ?? 0m,
                    Vuelto = v.VEN_Pagos.Sum(p => (decimal?)p.PAG_Vuelto) ?? 0m,
                    Usuario = v.VEN_Usuario,
                    Anulada = v.VEN_Anulada,
                    FechaAnulacion = v.VEN_FechaAnulacion,
                    MotivoAnulacion = v.VEN_MotivoAnulacion,
                    Detalles = v.VEN_Detalles.Select(d => new DetalleTicketDTO
                    {
                        Libro = d.DV_Libro.LIB_Titulo,
                        Cantidad = d.DV_Cantidad,
                        PrecioUnitario = d.DV_PrecioUnitario,
                        Subtotal = d.DV_Cantidad * d.DV_PrecioUnitario,
                    }).ToList(),
                    Devoluciones = v.VEN_Devoluciones.Where(d => !d.DEV_Anulada).OrderBy(d => d.DEV_ID)
                        .Select(d => new DevolucionTicketDTO(Devolucion.FormatearComprobante(d.DEV_ID), d.DEV_Fecha, d.DEV_Total)).ToList(),
                })
                .FirstOrDefaultAsync(ct);
        }
    }
}
