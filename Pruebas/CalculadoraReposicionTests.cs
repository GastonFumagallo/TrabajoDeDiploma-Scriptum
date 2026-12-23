using Controladora;
using Modelo;
using Xunit;

namespace Pruebas
{
    /// <summary>Mínimo, punto de reposición y óptimo sugeridos según las ventas, y cuándo no se sugiere nada.</summary>
    public class CalculadoraReposicionTests
    {
        private static readonly CriterioReposicion Habitual = new();

        private static ResultadoReposicion Calcular(int vendidas = 45, int dias = 90, int? plazo = 7, bool conProveedor = true,
            CriterioReposicion? criterio = null) => CalculadoraReposicion.Calcular(vendidas, dias, conProveedor, plazo, criterio ?? Habitual);

        [Theory(DisplayName = "Los tres valores se redondean hacia arriba y el óptimo parte del punto ya redondeado")]
        [InlineData(45, 90, 7, 4, 7, 22)]     // Rayuela
        [InlineData(9, 90, 10, 1, 2, 5)]      // Dune
        [InlineData(90, 90, 7, 7, 14, 44)]    // uno por día: cuentas exactas, sin redondeo de más
        [InlineData(45, 45, 7, 7, 14, 44)]    // libro nuevo: 45 en 45 días también es uno por día
        [InlineData(3, 365, 1, 1, 1, 2)]
        public void Valores(int vendidas, int dias, int plazo, int minimo, int punto, int optimo) =>
            Assert.Equal(new ParametrosStock(minimo, punto, optimo), Calcular(vendidas, dias, plazo).Sugerido);

        [Fact(DisplayName = "Usa el margen y la cobertura elegidos")]
        public void OtroCriterio() =>
            Assert.Equal(new ParametrosStock(0, 5, 65), Calcular(90, 90, 5, criterio: new(90, 0, 60)).Sugerido);

        [Theory(DisplayName = "Sin datos suficientes no sugiere y dice por qué")]
        [InlineData(0, 90, 7, true, CalculadoraReposicion.SinVentas)]
        [InlineData(-1, 90, 7, true, CalculadoraReposicion.SinVentas)]
        [InlineData(2, 90, 7, true, CalculadoraReposicion.PocasVentas)]
        [InlineData(3, 90, 7, true, null)]
        [InlineData(45, 29, 7, true, CalculadoraReposicion.LibroNuevo)]
        [InlineData(45, 30, 7, true, null)]
        [InlineData(0, 10, 7, true, CalculadoraReposicion.LibroNuevo)]
        [InlineData(45, 90, null, false, CalculadoraReposicion.SinProveedor)]
        [InlineData(45, 90, null, true, CalculadoraReposicion.SinPlazo)]
        public void Motivos(int vendidas, int dias, int? plazo, bool conProveedor, string? motivo)
        {
            var r = Calcular(vendidas, dias, plazo, conProveedor);
            Assert.Equal((motivo, motivo == null), (r.Motivo, r.Sugerido != null));
        }

        [Theory(DisplayName = "Los tres números tienen límites")]
        [InlineData(30, 0, 7, true)]
        [InlineData(365, 60, 180, true)]
        [InlineData(29, 7, 30, false)]
        [InlineData(366, 7, 30, false)]
        [InlineData(90, -1, 30, false)]
        [InlineData(90, 61, 30, false)]
        [InlineData(90, 7, 6, false)]
        [InlineData(90, 7, 181, false)]
        public void Limites(int periodo, int margen, int cobertura, bool valido) =>
            Assert.Equal(valido, new CriterioReposicion(periodo, margen, cobertura).Error == null);

        [Theory(DisplayName = "Los parámetros son válidos si 0 ≤ mínimo ≤ punto ≤ óptimo y el óptimo es mayor a 0")]
        [InlineData(0, 0, 1, true)]
        [InlineData(2, 2, 2, true)]
        [InlineData(0, 0, 0, false)]
        [InlineData(-1, 2, 3, false)]
        [InlineData(3, 2, 5, false)]
        [InlineData(1, 6, 5, false)]
        public void Coherencia(int minimo, int punto, int optimo, bool valido) =>
            Assert.Equal(valido, new ParametrosStock(minimo, punto, optimo).EsValido);
    }
}
