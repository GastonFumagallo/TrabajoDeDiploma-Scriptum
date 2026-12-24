using Modelo;
using Xunit;

namespace Pruebas
{
    /// <summary>Textos de los avisos del inicio: singular, plural y qué se omite.</summary>
    public class AvisosReposicionTests
    {
        private static string[] Textos(PendientesReposicion p) => p.Avisos().Select(a => a.Texto).ToArray();

        [Fact(DisplayName = "Sin nada pendiente no hay avisos")]
        public void Vacio() => Assert.Empty(new PendientesReposicion().Avisos());

        [Fact(DisplayName = "Cada pendiente da un aviso con su destino, en orden fijo")]
        public void Destinos() =>
            Assert.Equal(
                [DestinoInventario.FaltaPedir, DestinoInventario.OrdenesAtrasadas, DestinoInventario.Borradores, DestinoInventario.DevolucionesPendientes,
                    DestinoInventario.CuentasProveedor, DestinoInventario.CuentasProveedor],
                new PendientesReposicion { ParaPedir = 1, Atrasadas = 1, DiasDeAtraso = 1, Borradores = 1, Devoluciones = 1, FacturasVencidas = 1, FacturasPorVencer = 1 }.Avisos().Select(a => a.Destino));

        [Theory(DisplayName = "Libros para pedir: dice cuántos están sin stock, si hay alguno")]
        [InlineData(1, 0, "1 libro para pedir")]
        [InlineData(4, 0, "4 libros para pedir")]
        [InlineData(4, 1, "4 libros para pedir, 1 sin stock")]
        [InlineData(1, 1, "1 libro para pedir, sin stock")]
        [InlineData(3, 3, "3 libros para pedir, todos sin stock")]
        public void ParaPedir(int libros, int sinStock, string esperado) =>
            Assert.Equal([esperado], Textos(new PendientesReposicion { ParaPedir = libros, SinStock = sinStock }));

        [Theory(DisplayName = "Órdenes atrasadas: dice los días de la más vieja")]
        [InlineData(1, 1, "1 orden atrasada, desde hace 1 día")]
        [InlineData(1, 2, "1 orden atrasada, desde hace 2 días")]
        [InlineData(3, 9, "3 órdenes atrasadas, la más vieja desde hace 9 días")]
        public void Atrasadas(int ordenes, int dias, string esperado) =>
            Assert.Equal([esperado], Textos(new PendientesReposicion { Atrasadas = ordenes, DiasDeAtraso = dias }));

        [Theory(DisplayName = "Facturas vencidas y por vencer: dice cuánto falta pagar")]
        [InlineData(1, "1 factura de proveedor vencida: faltan pagar ", "1 factura de proveedor vence en los próximos 7 días: ")]
        [InlineData(3, "3 facturas de proveedores vencidas: faltan pagar ", "3 facturas de proveedores vencen en los próximos 7 días: ")]
        public void Facturas(int n, string vencidas, string porVencer) =>
            Assert.Equal([vencidas + $"{1500.5m:C2}", porVencer + $"{80m:C2}"],
                Textos(new PendientesReposicion { FacturasVencidas = n, MontoVencido = 1500.5m, FacturasPorVencer = n, MontoPorVencer = 80m }));

        [Theory(DisplayName = "Borradores y devoluciones, en singular y plural")]
        [InlineData(1, "1 borrador de orden sin enviar", "1 devolución sin respuesta del proveedor")]
        [InlineData(2, "2 borradores de orden sin enviar", "2 devoluciones sin respuesta del proveedor")]
        public void Otros(int n, string borradores, string devoluciones) =>
            Assert.Equal([borradores, devoluciones], Textos(new PendientesReposicion { Borradores = n, Devoluciones = n }));
    }
}
