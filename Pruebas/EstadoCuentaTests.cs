using Modelo;
using Xunit;

namespace Pruebas
{
    public class EstadoCuentaTests
    {
        private static EstadoCuenta Cuenta(decimal saldo, decimal limite = 100_000m) =>
            new(1, "Ana Pérez", limite, saldo);

        [Theory]
        [InlineData(100_000)]
        [InlineData(0.01)]
        public void AvisoDeuda_si_debe_muestra_el_importe(decimal saldo) =>
            Assert.Equal($"Este cliente debe {saldo:C2}", Cuenta(saldo).AvisoDeuda);

        [Fact]
        public void AvisoDeuda_si_debe_y_le_quitaron_el_limite_tambien_avisa() =>
            Assert.NotNull(Cuenta(500m, limite: 0m).AvisoDeuda);

        [Theory]
        [InlineData(0)]
        [InlineData(-300)]
        public void AvisoDeuda_sin_deuda_o_con_saldo_a_favor_no_avisa(decimal saldo) =>
            Assert.Null(Cuenta(saldo).AvisoDeuda);
    }
}
