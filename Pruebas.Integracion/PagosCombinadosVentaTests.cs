using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Registro de ventas pagadas con dos medios: seis libros de $ 10.000, una parte en efectivo y el resto con crédito.</summary>
    public class PagosCombinadosVentaTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private int libro, efectivo, credito;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await CajaService.Instancia.AbrirCajaAsync(0m);
            libro = await Base.CrearLibroAsync(10_000m, 10);
            efectivo = await Base.MedioAsync("Efectivo");
            credito = await Base.MedioAsync("Tarjeta de crédito");
        }

        [Fact(DisplayName = "Guarda un pago por medio, en orden, cada uno con su ajuste")]
        public async Task Registra_DosPagos()
        {
            var r = await FacadeVentas.Instancia.RegistrarVentaAsync(
                BaseDePruebas.SolicitudCombinada(libro, 6, efectivo, 20_000m, credito, recibido: 25_000m), 64_000m);
            Assert.True(r.Exito, r.Mensaje);

            await using var db = new Libreria();
            var venta = await db.Ventas.Include(v => v.VEN_Pagos).SingleAsync();
            Assert.Equal((64_000m, 4_000m, (int?)null), (venta.VEN_Total, venta.VEN_AjusteMedioPago, venta.MP_ID));
            var pagos = venta.VEN_Pagos.OrderBy(p => p.PAG_ID)
                .Select(p => (p.MP_ID, p.PAG_Monto, p.PAG_Ajuste, p.PAG_Recibido, p.PAG_Vuelto)).ToArray();
            Assert.Equal(new[] { (efectivo, 20_000m, 0m, 25_000m, 5_000m), (credito, 44_000m, 4_000m, 44_000m, 0m) }, pagos);
            Assert.Equal(4, await StockAsync(libro));
        }

        [Fact(DisplayName = "El orden de carga se respeta también al revés")]
        public async Task Registra_EnElOrdenDeCarga()
        {
            await Base.VenderCombinadoAsync(libro, 6, credito, 44_000m, efectivo);
            await using var db = new Libreria();
            Assert.Equal(new[] { (credito, 44_000m), (efectivo, 20_000m) },
                (await db.PagosVenta.OrderBy(p => p.PAG_ID).ToListAsync()).Select(p => (p.MP_ID, p.PAG_Monto)));
        }

        [Fact(DisplayName = "Con un solo medio, la venta lo guarda y el pago lleva el ajuste")]
        public async Task UnSoloMedio_GuardaElMedioYElAjuste()
        {
            await Base.VenderAsync(libro, 1, credito);
            await using var db = new Libreria();
            var venta = await db.Ventas.Include(v => v.VEN_Pagos).SingleAsync();
            Assert.Equal((credito, 1_000m, 1_000m), (venta.MP_ID, venta.VEN_AjusteMedioPago, venta.VEN_Pagos.Single().PAG_Ajuste));
        }

        [Fact(DisplayName = "Lo que no corresponde se rechaza sin guardar nada ni mover el stock")]
        public async Task Rechaza_SinGuardarNada()
        {
            await RechazaAsync("tiene que ser mayor a", BaseDePruebas.SolicitudCombinada(libro, 6, efectivo, 60_000m, credito));
            await RechazaAsync("no cubre", BaseDePruebas.SolicitudCombinada(libro, 6, efectivo, 20_000m, credito, recibido: 19_999.99m));

            var solicitud = BaseDePruebas.SolicitudCombinada(libro, 6, efectivo, 20_000m, credito);
            await using (var db = new Libreria())
                await db.MetodosPago.Where(m => m.MP_ID == credito).ExecuteUpdateAsync(s => s.SetProperty(m => m.MP_PorcentajeAjuste, 12m));
            await RechazaAsync("El total cambió", solicitud, esperado: 64_000m);

            await using (var db = new Libreria())
                await db.MetodosPago.Where(m => m.MP_ID == credito).ExecuteUpdateAsync(s => s.SetProperty(m => m.MP_Estado, false));
            await RechazaAsync("no existe o está inactivo", solicitud);

            async Task RechazaAsync(string motivo, SolicitudVenta s, decimal? esperado = null)
            {
                var r = await FacadeVentas.Instancia.RegistrarVentaAsync(s, esperado);
                Assert.False(r.Exito);
                Assert.Contains(motivo, r.Mensaje);
                await using var db = new Libreria();
                Assert.False(await db.Ventas.AnyAsync() || await db.PagosVenta.AnyAsync());
                Assert.Equal(10, await StockAsync(libro));
            }
        }
    }
}
