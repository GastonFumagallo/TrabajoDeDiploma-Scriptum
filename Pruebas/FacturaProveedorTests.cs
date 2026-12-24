using Modelo;
using Xunit;

namespace Pruebas
{
    public class FacturaProveedorTests
    {
        [Theory(DisplayName = "El número se guarda siempre con el mismo formato")]
        [InlineData("A 0003-00001245", "A 0003-00001245")]
        [InlineData("a 3-1245", "A 0003-00001245")]
        [InlineData("  B00012 - 7 ", "B 0012-00000007")]
        [InlineData("C-12345-99999999", "C 12345-99999999")]
        public void Numero(string escrito, string esperado) => Assert.Equal(esperado, FacturaProveedor.NormalizarNumero(escrito));

        [Theory(DisplayName = "Sin letra, punto de venta y número no es una factura")]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("0003-00001245")]
        [InlineData("A 1245")]
        [InlineData("X 0003-00001245")]
        [InlineData("A 0000-00001245")]
        [InlineData("A 0003-00000000")]
        [InlineData("A 123456-1")]
        [InlineData("A 1-123456789")]
        public void NumeroInvalido(string? escrito) => Assert.Null(FacturaProveedor.NormalizarNumero(escrito));

        [Theory(DisplayName = "Diferencia: total menos otros importes menos lo recibido")]
        [InlineData(1080, 0, 1080, 0)]
        [InlineData(1200, 120, 1080, 0)]
        [InlineData(1000, -80, 1080, 0)]
        [InlineData(1100, 0, 1080, 20)]
        [InlineData(1000, 0, 1080, -80)]
        public void Diferencia(int total, int otros, int recibido, int esperada) => Assert.Equal(esperada, FacturaProveedor.Diferencia(total, otros, recibido));
    }
}
