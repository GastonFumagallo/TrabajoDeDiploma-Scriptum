using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    public class ProteccionBaseRealTests
    {
        [Theory(DisplayName = "Las pruebas no arrancan contra otra base")]
        [InlineData("Server=x;Database=Libreria")]
        [InlineData("Server=x;Database=Libreria_Pruebas_Vieja")]
        public void NoArrancaContraOtraBase(string cadena) =>
            Assert.Throws<InvalidOperationException>(() => BaseDePruebas.ExigirBaseDePruebas(cadena));
    }

    public class RegistrarVentaTests(BaseDePruebas b) : PruebaConBase(b)
    {
        [Fact(DisplayName = "Registra venta, detalle, pago y movimiento, y descuenta stock")]
        public async Task RegistraVentaCompletaYDescuentaStock()
        {
            await CajaService.Instancia.AbrirCajaAsync(0m);
            int libro = await Base.CrearLibroAsync(10_000m, 5);

            int id = await Base.VenderAsync(libro, 2, await Base.MedioAsync("Efectivo"));

            await using var db = new Libreria();
            Assert.Equal(20_000m, (await db.Ventas.SingleAsync()).VEN_Total);
            Assert.Equal(2, (await db.DetallesVenta.SingleAsync()).DV_Cantidad);
            Assert.Equal(20_000m, (await db.PagosVenta.SingleAsync()).PAG_Monto);
            var movimiento = await db.MovimientosStock.SingleAsync();
            Assert.Equal(-2, movimiento.MOV_Cantidad);
            Assert.Equal(Venta.FormatearComprobante(id), movimiento.MOV_Referencia);
            Assert.Equal(3, await StockAsync(libro));
        }

        [Fact(DisplayName = "Dos ventas simultáneas del último ejemplar: sólo una se registra")]
        public async Task DosVentasDelUltimoEjemplar_SoloUnaSeRegistra()
        {
            await CajaService.Instancia.AbrirCajaAsync(0m);
            int libro = await Base.CrearLibroAsync(10_000m, 1);
            var solicitud = BaseDePruebas.Solicitud(libro, 1, await Base.MedioAsync("Efectivo"));

            var resultados = await Task.WhenAll(
                Task.Run(() => FacadeVentas.Instancia.RegistrarVentaAsync(solicitud)),
                Task.Run(() => FacadeVentas.Instancia.RegistrarVentaAsync(solicitud)));

            Assert.Single(resultados, r => r.Exito);
            Assert.Equal(0, await StockAsync(libro));
            await using var db = new Libreria();
            Assert.Equal(1, await db.Ventas.CountAsync());
        }

        [Fact(DisplayName = "Si el precio cambió desde que se armó el carrito, no se registra")]
        public async Task PrecioCambiado_RechazaYNoGuarda()
        {
            await CajaService.Instancia.AbrirCajaAsync(0m);
            int libro = await Base.CrearLibroAsync(10_000m, 5);
            await using (var db = new Libreria())
                await db.Libros.ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_PrecioVenta, 11_000m));

            await AssertRechazadaAsync(libro, await Base.MedioAsync("Efectivo"), totalEsperado: 10_000m);
        }

        [Fact(DisplayName = "Si el porcentaje del medio cambió desde que se armó el carrito, no se registra")]
        public async Task PorcentajeCambiado_RechazaYNoGuarda()
        {
            await CajaService.Instancia.AbrirCajaAsync(0m);
            int libro = await Base.CrearLibroAsync(10_000m, 5);
            int credito = await Base.MedioAsync("Tarjeta de crédito");
            await using (var db = new Libreria())
                await db.MetodosPago.Where(m => m.MP_ID == credito).ExecuteUpdateAsync(s => s.SetProperty(m => m.MP_PorcentajeAjuste, 12m));

            await AssertRechazadaAsync(libro, credito, totalEsperado: 11_000m);
        }

        private async Task AssertRechazadaAsync(int libro, int medio, decimal totalEsperado)
        {
            var resultado = await FacadeVentas.Instancia.RegistrarVentaAsync(BaseDePruebas.Solicitud(libro, 1, medio), totalEsperado);
            Assert.False(resultado.Exito);
            Assert.StartsWith("El total cambió desde que se armó el carrito", resultado.Mensaje);
            Assert.Equal(5, await StockAsync(libro));
            await using var db = new Libreria();
            Assert.Equal(0, await db.Ventas.CountAsync());
        }
    }
}
