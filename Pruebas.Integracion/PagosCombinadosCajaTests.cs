using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Arqueo y anulación de una venta de $ 64.000: $ 20.000 en efectivo y $ 44.000 con crédito, en una caja que abre con $ 1.000.
    /// </summary>
    public class PagosCombinadosCajaTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private static readonly CajaService Caja = CajaService.Instancia;
        private int caja, libro, venta;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            caja = await Caja.AbrirCajaAsync(1_000m);
            libro = await Base.CrearLibroAsync(10_000m, 10);
            venta = await Base.VenderCombinadoAsync(libro, 6, await Base.MedioAsync("Efectivo"), 20_000m, await Base.MedioAsync("Tarjeta de crédito"));
        }

        private static readonly (string, int, decimal)[] LoSuyo = { ("Efectivo", 1, 20_000m), ("Tarjeta de crédito", 1, 44_000m) };

        private static (string, int, decimal)[] Medios(IEnumerable<TotalMedioCajaDTO> totales) =>
            totales.Select(t => (t.MedioPago, t.Cantidad, t.Total)).ToArray();

        private Task<ResultadoVenta> AnularAsync() => FacadeVentas.Instancia.AnularVentaAsync(venta, "Se arrepintió");

        [Fact(DisplayName = "El arqueo suma a cada medio lo suyo y cuenta la venta una sola vez")]
        public async Task Arqueo_CadaMedioLoSuyo()
        {
            var arqueo = await Caja.ObtenerArqueoAsync(caja);
            Assert.Equal(LoSuyo, Medios(arqueo.TotalesPorMedio));
            Assert.Equal((1, 64_000m, 21_000m), (arqueo.CantidadVentas, arqueo.TotalVentas, arqueo.EfectivoEsperado));

            await Caja.CerrarCajaAsync(caja, 21_000m, null);
            Assert.Equal(LoSuyo, Medios((await Caja.ObtenerDetalleCajaAsync(caja)).TotalesPorMedio));
        }

        [Fact(DisplayName = "Anulada en la misma caja, sale de los dos medios")]
        public async Task AnularEnLaMismaCaja()
        {
            var r = await AnularAsync();
            Assert.Equal((true, 0m, 44_000m), (r.Exito, r.EfectivoReintegrado, r.PorOtrosMedios));
            var arqueo = await Caja.ObtenerArqueoAsync(caja);
            Assert.Equal((1_000m, 0m), (arqueo.EfectivoEsperado, arqueo.TotalVentas));
        }

        [Fact(DisplayName = "Anulada desde otra caja, sólo sale la parte en efectivo y la cerrada no cambia")]
        public async Task AnularDesdeOtraCaja()
        {
            await Caja.CerrarCajaAsync(caja, 21_000m, null);
            int nueva = await Caja.AbrirCajaAsync(20_000m);

            var previa = await FacadeVentas.Instancia.PrevisualizarAnulacionAsync(venta);
            Assert.Equal((20_000m, nueva, 44_000m, "Tarjeta de crédito"),
                (previa.EfectivoAReintegrar, previa.CajaId, previa.PorOtrosMedios, previa.OtrosMedios));
            var r = await AnularAsync();
            Assert.Equal((true, 20_000m, 44_000m), (r.Exito, r.EfectivoReintegrado, r.PorOtrosMedios));

            Assert.Equal(0m, (await Caja.ObtenerArqueoAsync(nueva)).EfectivoEsperado);
            Assert.Equal(LoSuyo, Medios((await Caja.ObtenerDetalleCajaAsync(caja)).TotalesPorMedio));
            Assert.Equal(10, await StockAsync(libro));
        }

        [Fact(DisplayName = "Sin efectivo para esa parte, no se puede anular desde otra caja")]
        public async Task AnularDesdeOtraCaja_SinEfectivo()
        {
            await Caja.CerrarCajaAsync(caja, 21_000m, null);
            await Caja.AbrirCajaAsync(19_999.99m);
            var r = await AnularAsync();
            Assert.False(r.Exito);
            Assert.Contains($"reintegrar {20_000m:C2}", r.Mensaje);
            Assert.Equal(4, await StockAsync(libro));
        }

        [Fact(DisplayName = "Una venta sólo con tarjeta también avisa lo que se devuelve por fuera")]
        public async Task AnularSoloTarjeta()
        {
            venta = await Base.VenderAsync(libro, 1, await Base.MedioAsync("Tarjeta de crédito"));
            Assert.Equal(11_000m, (await AnularAsync()).PorOtrosMedios);
        }
    }
}
