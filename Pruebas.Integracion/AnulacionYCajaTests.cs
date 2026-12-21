using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// De qué caja sale el efectivo al anular una venta. Escenario base: caja 1 (fondo 0) con una venta de
    /// $ 10.000, cerrada; después se abre la caja 2.
    /// </summary>
    public class AnulacionYCajaTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private const string Motivo = "El cliente devolvió el libro";
        private static readonly CajaService Caja = CajaService.Instancia;
        private int libro;

        private static Task<ResultadoVenta> AnularAsync(int venta) => FacadeVentas.Instancia.AnularVentaAsync(venta, Motivo);

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            libro = await Base.CrearLibroAsync(10_000m, 5);
        }

        /// <summary>Vende $ 10.000 (sin ajuste) en una caja nueva y la cierra.</summary>
        private async Task<(int Caja, int Venta)> VenderYCerrarAsync(string medio = "Efectivo")
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await Base.VenderAsync(libro, 1, await Base.MedioAsync(medio));
            await Caja.CerrarCajaAsync(caja, medio == "Efectivo" ? 10_000m : 0m, null);
            return (caja, venta);
        }

        private static async Task<Venta> VentaAsync(int id)
        {
            await using var db = new Libreria();
            return await db.Ventas.AsNoTracking().SingleAsync(v => v.VEN_ID == id);
        }

        private async Task AssertSinAnularAsync(int venta)
        {
            var v = await VentaAsync(venta);
            Assert.False(v.VEN_Anulada);
            Assert.Null(v.CAJ_ReintegroID);
            Assert.Equal(4, await StockAsync(libro));
        }

        [Fact(DisplayName = "Con la caja original abierta, la venta sale del arqueo sin reintegro")]
        public async Task CajaOriginalAbierta_SaleDelArqueoSinReintegro()
        {
            int caja = await Caja.AbrirCajaAsync(5_000m);
            int venta = await Base.VenderAsync(libro, 1, await Base.MedioAsync("Efectivo"));
            Assert.True((await AnularAsync(venta)).Exito);

            var arqueo = await Caja.ObtenerArqueoAsync(caja);
            Assert.Null((await VentaAsync(venta)).CAJ_ReintegroID);
            Assert.Equal((0m, 0, 5_000m), (arqueo.ReintegrosEfectivo, arqueo.CantidadReintegros, arqueo.EfectivoEsperado));
        }

        [Fact(DisplayName = "Con la caja original cerrada, el efectivo sale de la caja abierta y el arqueo viejo no cambia")]
        public async Task CajaCerrada_Efectivo_RestaEnLaCajaAbierta()
        {
            var (vieja, venta) = await VenderYCerrarAsync();
            var antes = await Caja.ObtenerDetalleCajaAsync(vieja);
            int abierta = await Caja.AbrirCajaAsync(20_000m);

            Assert.True((await AnularAsync(venta)).Exito);

            Assert.Equal(abierta, (await VentaAsync(venta)).CAJ_ReintegroID);
            Assert.Equal(5, await StockAsync(libro));
            var arqueo = await Caja.ObtenerArqueoAsync(abierta);
            Assert.Equal((10_000m, 1, 10_000m, 0m),
                (arqueo.ReintegrosEfectivo, arqueo.CantidadReintegros, arqueo.EfectivoEsperado, arqueo.TotalVentas));

            var despues = await Caja.ObtenerDetalleCajaAsync(vieja);
            Assert.Equivalent(antes.Caja, despues.Caja, strict: true);
            Assert.Equal(antes.TotalesPorMedio, despues.TotalesPorMedio);
            Assert.Equal(1, despues.VentasAnuladasLuego);
        }

        [Fact(DisplayName = "El resultado de la anulación dice cuánto efectivo salió y de qué caja")]
        public async Task ElResultadoInformaElReintegro()
        {
            var (_, venta) = await VenderYCerrarAsync();
            int abierta = await Caja.AbrirCajaAsync(20_000m);
            var conReintegro = await AnularAsync(venta);
            Assert.Equal((10_000m, (int?)abierta), (conReintegro.EfectivoReintegrado, conReintegro.CajaReintegroId));

            var sinReintegro = await AnularAsync(await Base.VenderAsync(libro, 1, await Base.MedioAsync("Efectivo")));
            Assert.Equal((0m, (int?)null), (sinReintegro.EfectivoReintegrado, sinReintegro.CajaReintegroId));
        }

        [Fact(DisplayName = "Una venta anterior al control de caja se reintegra desde la caja abierta")]
        public async Task VentaSinCaja_Efectivo_UsaLaCajaAbierta()
        {
            var (_, venta) = await VenderYCerrarAsync();
            await using (var db = new Libreria())
                await db.Ventas.ExecuteUpdateAsync(s => s.SetProperty(v => v.CAJ_ID, (int?)null));
            int abierta = await Caja.AbrirCajaAsync(20_000m);

            Assert.True((await AnularAsync(venta)).Exito);
            Assert.Equal(abierta, (await VentaAsync(venta)).CAJ_ReintegroID);
        }

        [Fact(DisplayName = "Sin caja abierta no se puede devolver efectivo")]
        public async Task SinCajaAbierta_Efectivo_SeRechaza()
        {
            var (_, venta) = await VenderYCerrarAsync();
            var resultado = await AnularAsync(venta);
            Assert.False(resultado.Exito);
            Assert.Contains("caja abierta", resultado.Mensaje);
            await AssertSinAnularAsync(venta);
        }

        [Theory(DisplayName = "El reintegro no puede superar el efectivo de la caja abierta")]
        [InlineData("9999.99", false)]
        [InlineData("10000.00", true)]
        public async Task EfectivoDeLaCaja_LimitaElReintegro(string fondo, bool alcanza)
        {
            var (_, venta) = await VenderYCerrarAsync();
            int abierta = await Caja.AbrirCajaAsync(decimal.Parse(fondo, System.Globalization.CultureInfo.InvariantCulture));

            Assert.Equal(alcanza, (await AnularAsync(venta)).Exito);
            if (alcanza)
                Assert.Equal(0m, (await Caja.ObtenerArqueoAsync(abierta)).EfectivoEsperado);
            else
                await AssertSinAnularAsync(venta);
        }

        [Fact(DisplayName = "Las ventas en efectivo del día también cubren el reintegro")]
        public async Task VentasDeLaCajaAbierta_CubrenElReintegro()
        {
            var (_, venta) = await VenderYCerrarAsync();
            int abierta = await Caja.AbrirCajaAsync(0m);
            await Base.VenderAsync(libro, 1, await Base.MedioAsync("Efectivo"));

            Assert.True((await AnularAsync(venta)).Exito);
            var arqueo = await Caja.ObtenerArqueoAsync(abierta);
            Assert.Equal((10_000m, 10_000m, 0m), (arqueo.VentasEfectivo, arqueo.ReintegrosEfectivo, arqueo.EfectivoEsperado));
        }

        [Fact(DisplayName = "Anular una venta de la caja abierta tampoco puede dejar el efectivo en negativo")]
        public async Task CajaOriginalAbierta_SinEfectivo_SeRechaza()
        {
            var (_, vieja) = await VenderYCerrarAsync();
            int abierta = await Caja.AbrirCajaAsync(0m);
            int deHoy = await Base.VenderAsync(libro, 1, await Base.MedioAsync("Efectivo"));
            Assert.True((await AnularAsync(vieja)).Exito);   // se llevó los $ 10.000 de la venta de hoy

            var resultado = await AnularAsync(deHoy);
            Assert.False(resultado.Exito);
            Assert.Contains("efectivo suficiente", resultado.Mensaje);
            Assert.Equal(0m, (await Caja.ObtenerArqueoAsync(abierta)).EfectivoEsperado);
        }

        [Fact(DisplayName = "Anular otra vez avisa que ya estaba anulada, aunque no haya caja abierta")]
        public async Task YaAnulada_SinCajaAbierta_AvisaQueYaEstaba()
        {
            var (_, venta) = await VenderYCerrarAsync();
            int abierta = await Caja.AbrirCajaAsync(20_000m);
            await AnularAsync(venta);
            await Caja.CerrarCajaAsync(abierta, 10_000m, null);

            Assert.Contains("ya estaba anulada", (await AnularAsync(venta)).Mensaje);
        }

        [Fact(DisplayName = "Una venta con tarjeta de una caja cerrada se anula sin caja abierta ni efectivo")]
        public async Task CajaCerrada_Tarjeta_NoExigeCajaNiRestaEfectivo()
        {
            var (_, venta) = await VenderYCerrarAsync("Tarjeta de crédito");
            Assert.True((await AnularAsync(venta)).Exito);
            Assert.Null((await VentaAsync(venta)).CAJ_ReintegroID);
        }

        [Fact(DisplayName = "Se puede anular aunque el medio de pago esté desactivado")]
        public async Task MedioDesactivado_SeAnulaIgual()
        {
            var (_, venta) = await VenderYCerrarAsync();
            await using (var db = new Libreria())
                await db.MetodosPago.Where(m => m.MP_Nombre == "Efectivo").ExecuteUpdateAsync(s => s.SetProperty(m => m.MP_Estado, false));
            int abierta = await Caja.AbrirCajaAsync(20_000m);

            Assert.True((await AnularAsync(venta)).Exito);
            Assert.Equal(10_000m, (await Caja.ObtenerArqueoAsync(abierta)).ReintegrosEfectivo);
        }

        [Fact(DisplayName = "Anular dos veces a la vez: un solo reintegro y una sola reposición")]
        public async Task AnularDosVecesALaVez_UnSoloReintegro()
        {
            var (_, venta) = await VenderYCerrarAsync();
            int abierta = await Caja.AbrirCajaAsync(50_000m);

            var resultados = await Task.WhenAll(Task.Run(() => AnularAsync(venta)), Task.Run(() => AnularAsync(venta)));

            Assert.Single(resultados, r => r.Exito);
            Assert.Equal(5, await StockAsync(libro));
            Assert.Equal(10_000m, (await Caja.ObtenerArqueoAsync(abierta)).ReintegrosEfectivo);
            await using var db = new Libreria();
            Assert.Equal(1, await db.MovimientosStock.CountAsync(m => m.MOV_Tipo == TipoMovimientoStock.AnulacionVenta));
        }

        [Fact(DisplayName = "Cerrar la caja durante una anulación: el reintegro entra en el arqueo o se rechaza")]
        public async Task CerrarDuranteUnaAnulacion_NoQuedaAfuera()
        {
            for (int i = 0; i < 5; i++)
            {
                var (_, venta) = await VenderYCerrarAsync();
                int abierta = await Caja.AbrirCajaAsync(20_000m);

                var anulacion = Task.Run(() => AnularAsync(venta));
                var cierre = Task.Run(() => Caja.CerrarCajaAsync(abierta, 20_000m, "Cierre simultáneo"));
                await Task.WhenAll(anulacion, cierre);

                bool anulada = (await anulacion).Exito;
                Assert.Equal(anulada, (await VentaAsync(venta)).VEN_Anulada);
                var cerrada = (await Caja.ObtenerDetalleCajaAsync(abierta)).Caja;
                Assert.Equal(anulada ? 10_000m : 0m, cerrada.ReintegrosEfectivo);
                Assert.Equal(anulada ? 10_000m : 20_000m, cerrada.EfectivoEsperado);
            }
        }

        [Fact(DisplayName = "Cerrar la caja durante una venta: la venta entra en el arqueo o se rechaza")]
        public async Task CerrarDuranteUnaVenta_NoQuedaAfuera()
        {
            int efectivo = await Base.MedioAsync("Efectivo");
            for (int i = 0; i < 5; i++)
            {
                int caja = await Caja.AbrirCajaAsync(0m);
                var venta = Task.Run(() => FacadeVentas.Instancia.RegistrarVentaAsync(BaseDePruebas.Solicitud(libro, 1, efectivo)));
                var cierre = Task.Run(() => Caja.CerrarCajaAsync(caja, 0m, "Cierre simultáneo"));
                await Task.WhenAll(venta, cierre);

                Assert.Equal((await venta).Exito ? 10_000m : 0m, (await cierre).TotalVentas);
            }
        }

        [Fact(DisplayName = "El cierre guarda los reintegros y el historial los muestra")]
        public async Task ElCierreGuardaLosReintegros()
        {
            var (_, venta) = await VenderYCerrarAsync();
            int abierta = await Caja.AbrirCajaAsync(20_000m);
            await AnularAsync(venta);

            var cierre = await Caja.CerrarCajaAsync(abierta, 10_000m, null);
            Assert.Equal((10_000m, 0m), (cierre.ReintegrosEfectivo, cierre.Diferencia));
            var historial = (await Caja.ObtenerDetalleCajaAsync(abierta)).Caja;
            Assert.Equal((10_000m, 10_000m), (historial.ReintegrosEfectivo, historial.EfectivoEsperado));
        }

        [Fact(DisplayName = "La vista previa informa de qué caja sale el efectivo, o por qué no se puede")]
        public async Task VistaPrevia_InformaCajaOImpedimento()
        {
            var (_, venta) = await VenderYCerrarAsync();
            Assert.NotNull((await FacadeVentas.Instancia.PrevisualizarAnulacionAsync(venta)).Impedimento);

            int abierta = await Caja.AbrirCajaAsync(20_000m);
            Assert.Equal(new VistaPreviaAnulacion(10_000m, abierta, null), await FacadeVentas.Instancia.PrevisualizarAnulacionAsync(venta));

            int deHoy = await Base.VenderAsync(libro, 1, await Base.MedioAsync("Efectivo"));
            Assert.Equal(new VistaPreviaAnulacion(0m, null, null), await FacadeVentas.Instancia.PrevisualizarAnulacionAsync(deHoy));
        }
    }
}
