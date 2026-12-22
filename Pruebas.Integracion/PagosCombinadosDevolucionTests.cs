using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Devoluciones de una venta de seis libros pagada con $ 20.000 en efectivo y $ 44.000 con crédito.</summary>
    public class PagosCombinadosDevolucionTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private const string Motivo = "Ya lo tenía";
        private static readonly CajaService Caja = CajaService.Instancia;
        private static readonly DevolucionesService Servicio = DevolucionesService.Instancia;
        private int caja, libro, efectivo, credito, venta;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            caja = await Caja.AbrirCajaAsync(0m);
            libro = await Base.CrearLibroAsync(10_000m, 10);
            efectivo = await Base.MedioAsync("Efectivo");
            credito = await Base.MedioAsync("Tarjeta de crédito");
            venta = await Base.VenderCombinadoAsync(libro, 6, efectivo, 20_000m, credito);
        }

        private async Task<ResultadoDevolucion> DevolverAsync(int cantidad)
        {
            var datos = await Servicio.PrepararAsync(venta);
            var items = new[] { new ItemDevolucion(datos.Lineas.Single().DetalleId, cantidad, 0) };
            return await Servicio.RegistrarAsync(new(venta, datos.CajaId ?? 0, items, Motivo, Servicio.Calcular(datos, items).Total));
        }

        /// <summary>Lo reintegrado por devoluciones vigentes, en efectivo y con crédito.</summary>
        private async Task<(decimal, decimal)> ReintegradoAsync()
        {
            await using var db = new Libreria();
            async Task<decimal> Por(int medio) => await db.ReintegrosDevolucion
                .Where(r => r.RDV_Pago.MP_ID == medio && r.RDV_Pago.VEN_ID == venta && !r.RDV_Devolucion.DEV_Anulada).SumAsync(r => r.RDV_Monto);
            return (await Por(efectivo), await Por(credito));
        }

        [Fact(DisplayName = "Devolver la mitad: $ 10.000 en efectivo y $ 22.000 a la tarjeta")]
        public async Task DevolverLaMitad()
        {
            var r = await DevolverAsync(3);
            Assert.Equal(32_000m, r.Total);
            Assert.Equal(new[] { ("Efectivo", true, 10_000m), ("Tarjeta de crédito", false, 22_000m) },
                r.Reintegros.Select(x => (x.Medio, x.EsEfectivo, x.Monto)));
            Assert.Equal((10_000m, 22_000m), await ReintegradoAsync());

            var arqueo = await Caja.ObtenerArqueoAsync(caja);
            Assert.Equal((10_000m, 10_000m, 22_000m), (arqueo.EfectivoEsperado, arqueo.DevolucionesEfectivo, arqueo.DevolucionesOtrosMedios));

            var ticket = (await Servicio.GenerarTicketAsync(r.DevolucionId))!;
            Assert.Equal("Efectivo + Tarjeta de crédito", ticket.MedioPago);
            Assert.Equal(new[] { new ImporteMedioDTO("Efectivo", 10_000m), new("Tarjeta de crédito", 22_000m) }, ticket.Reintegros);
        }

        [Fact(DisplayName = "Devolviendo de a uno, cada medio termina en su importe exacto")]
        public async Task DevolverTodoEnPartes()
        {
            for (int i = 0; i < 6; i++) await DevolverAsync(1);
            Assert.Equal((20_000m, 44_000m), await ReintegradoAsync());
            Assert.Equal(0m, (await Caja.ObtenerArqueoAsync(caja)).EfectivoEsperado);
        }

        [Fact(DisplayName = "Anular una del medio y devolver el resto no pasa a ningún medio de lo que cobró")]
        public async Task AnularUnaIntermedia_YDevolverElResto()
        {
            await DevolverAsync(1);
            var segunda = await DevolverAsync(1);
            await DevolverAsync(2);
            await Servicio.AnularAsync(segunda.DevolucionId, Motivo);
            await DevolverAsync(3);
            Assert.Equal((20_000m, 44_000m), await ReintegradoAsync());
        }

        [Theory(DisplayName = "El efectivo disponible se compara sólo con la parte en efectivo")]
        [InlineData(10_000, true)]
        [InlineData(9_999, false)]
        public async Task EfectivoInsuficiente_MiraSoloSuParte(int enCaja, bool alcanza)
        {
            await Caja.CerrarCajaAsync(caja, 20_000m, null);
            await Caja.AbrirCajaAsync(enCaja);
            if (alcanza)
                Assert.Equal(32_000m, (await DevolverAsync(3)).Total);
            else
                Assert.Contains($"{10_000m:C2}", (await Assert.ThrowsAsync<ReglaNegocioException>(() => DevolverAsync(3))).Message);
        }

        [Fact(DisplayName = "Se puede devolver aunque uno de los medios ya no esté activo")]
        public async Task ConMedioInactivo_SePuedeDevolver()
        {
            await using (var db = new Libreria())
                await db.MetodosPago.Where(m => m.MP_ID == credito).ExecuteUpdateAsync(s => s.SetProperty(m => m.MP_Estado, false));
            await DevolverAsync(6);
            Assert.Equal((20_000m, 44_000m), await ReintegradoAsync());
        }
    }
}
