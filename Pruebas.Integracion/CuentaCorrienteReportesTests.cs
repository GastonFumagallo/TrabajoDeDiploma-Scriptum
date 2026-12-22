using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Lo fiado en el listado de ventas y el reporte de cuentas corrientes.</summary>
    public class CuentaCorrienteReportesTests(BaseDePruebas b) : PruebaCuentaCorriente(b)
    {
        private static async Task<MetricasVentas> MetricasAsync(int? medio = null, DateTime? desde = null) =>
            (await ControladoraVentas.Instancia.BuscarVentasAsync(new FiltroVentas { MetodoPagoId = medio, Desde = desde }, 1, 20)).Metricas;

        private static Task<ResultadoReporte> ReporteAsync(TipoReporte tipo) => ReporteService.Instancia.GenerarAsync(new ParametrosReporte
        {
            Tipo = tipo, Desde = DateTime.Today, Hasta = DateTime.Today, Agrupacion = Agrupacion.Mensual,
        });

        [Fact(DisplayName = "Listado: lo fiado neto de devoluciones, según los filtros, y un cobro no lo cambia")]
        public async Task Listado_TotalFiado()
        {
            int venta = await VenderAsync(4, new(efectivo, 20_000m), new(cuenta));
            await VenderAsync(1, new PagoSolicitud(efectivo));
            await DevolverAsync(venta, 2);
            await CobrarAsync(5_000m);
            int anulada = await FiarAsync(1);
            Assert.True((await FacadeVentas.Instancia.AnularVentaAsync(anulada, "Error de carga")).Exito);

            var todas = await MetricasAsync();
            Assert.Equal((50_000m, 30_000m, 10_000m), (todas.TotalVendido, todas.TotalRecaudado, todas.TotalFiado));
            Assert.Equal(10_000m, (await MetricasAsync(cuenta)).TotalFiado);
            Assert.Equal(0m, (await MetricasAsync(efectivo)).TotalFiado);
            Assert.Equal(0m, (await MetricasAsync(desde: DateTime.Today.AddDays(1))).TotalFiado);
        }

        [Fact(DisplayName = "Reporte: de la mayor deuda a la menor, con los dados de baja y el saldo a favor aparte")]
        public async Task Reporte_CuentasCorrientes()
        {
            int bruno = await Base.CrearClienteAsync(90_000m, "Bruno"), carla = await Base.CrearClienteAsync(90_000m, "Carla");
            await Base.CrearClienteAsync(90_000m, "Sin movimientos");
            int deAna = await FiarAsync(1);
            await CobrarAsync(10_000m);
            await DevolverAsync(deAna, 1);                       // Ana: 10.000 a favor
            ana = bruno; await FiarAsync(2);                     // Bruno: 20.000, después de baja
            ana = carla; await FiarAsync(4); await CobrarAsync(10_000m);   // Carla: 30.000
            await using (var db = new Libreria())
                await db.Clientes.Where(c => c.CLI_ID == bruno).ExecuteUpdateAsync(s => s.SetProperty(c => c.CLI_Activo, false));

            var r = await ReporteAsync(TipoReporte.CuentasCorrientes);
            var filas = r.Filas.Cast<CuentaCorrienteReporteDTO>().ToList();
            Assert.Equal(new[] { ("Carla", 90_000m, 30_000m, 60_000m), ("Bruno", 90_000m, 20_000m, 70_000m), ("Ana Pérez", 50_000m, -10_000m, 60_000m) },
                filas.Select(f => (f.Cliente, f.Limite, f.Saldo, f.Disponible)));
            Assert.Equal(new[] { (true, true), (true, false), (true, true) }, filas.Select(f => (f.UltimaCompra != null, f.UltimoCobro != null)));
            Assert.Equal((50_000m, 10_000m), (r.Kpis[0].Valor, r.Kpis[1].Valor));
        }

        [Fact(DisplayName = "Un cobro no cambia ningún importe de los reportes de ventas")]
        public async Task Cobro_NoCambiaLosReportesDeVentas()
        {
            await FiarAsync(2);
            var tipos = new[] { TipoReporte.VentasPorPeriodo, TipoReporte.VentasPorMedioPago, TipoReporte.MejoresClientes };
            async Task<List<decimal>> KpisAsync() { var l = new List<decimal>(); foreach (var t in tipos) l.AddRange((await ReporteAsync(t)).Kpis.Select(k => k.Valor)); return l; }

            var antes = await KpisAsync();
            await CobrarAsync(15_000m);
            Assert.Equal(antes, await KpisAsync());
            Assert.Contains(20_000m, antes);
        }
    }
}
