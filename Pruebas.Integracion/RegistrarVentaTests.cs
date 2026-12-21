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
    }
}
