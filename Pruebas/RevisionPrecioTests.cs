using Modelo;
using Xunit;

namespace Pruebas
{
    /// <summary>Precio que se propone cuando una entrega cambia el costo de un libro, y cuándo no se propone.</summary>
    public class RevisionPrecioTests
    {
        private static RevisionPrecioDTO Libro(decimal costoAnterior = 10_000m, decimal recibido = 12_000m, decimal precio = 16_000m,
            decimal? costoActual = null, decimal? precioActual = null, bool activo = true) => new()
        {
            CostoAnterior = costoAnterior, CostoRecibido = recibido, PrecioAnterior = precio,
            CostoActual = costoActual ?? recibido, PrecioActual = precioActual ?? precio, Activo = activo,
        };

        [Theory(DisplayName = "Conserva el margen y redondea hacia arriba")]
        [InlineData(10_000, 12_000, 16_000, 100, 19_200)]   // exacto: no suma otro redondeo
        [InlineData(9_000, 15_500, 15_000, 100, 25_900)]    // 25.833,33
        [InlineData(9_000, 15_500, 15_000, 10, 25_840)]
        [InlineData(9_000, 15_500, 15_000, 1, 25_834)]
        [InlineData(9_000, 15_500, 15_000, 500, 26_000)]
        [InlineData(12_000, 11_000, 20_000, 100, 18_400)]   // bajó: 18.333,33
        [InlineData(3, 4, 6, 1, 8)]                         // 6 × 4 ÷ 3 es exacto aunque 4 ÷ 3 no lo sea
        public void Propone(int costoAnterior, int recibido, int precio, int redondeo, int esperado) =>
            Assert.Equal(esperado, Libro(costoAnterior, recibido, precio).Proponer(redondeo));

        [Theory(DisplayName = "Sin un margen que conservar no propone, y dice por qué")]
        [InlineData(0, 12_000, 16_000, RevisionPrecioDTO.SinCostoAnterior)]
        [InlineData(16_000, 17_000, 16_000, RevisionPrecioDTO.BajoCosto)]
        [InlineData(18_000, 15_000, 16_000, RevisionPrecioDTO.YaSinGanancia)]
        [InlineData(10_000, 0, 16_000, RevisionPrecioDTO.CostoCero)]
        public void NoPropone(int costoAnterior, int recibido, int precio, string aviso)
        {
            var libro = Libro(costoAnterior, recibido, precio);
            Assert.Null(libro.Proponer(100));
            Assert.Equal(aviso, libro.Aviso);
            Assert.True(libro.SePuede);
        }

        [Fact(DisplayName = "Si el costo bajó, el redondeo nunca sube ni repite el precio")]
        public void BajaChica()
        {
            Assert.Null(Libro(10_000m, 9_999m, 16_050m).Proponer(100));   // 16.048,40 → 16.100
            Assert.Null(Libro(10_000m, 9_999m, 16_000m).Proponer(100));   // 15.998,40 → 16.000
            Assert.Equal(15_999m, Libro(10_000m, 9_999m, 16_000m).Proponer(1));
        }

        [Theory(DisplayName = "Avisa cómo queda la venta si no se cambia el precio")]
        [InlineData(15_999, null)]
        [InlineData(16_000, RevisionPrecioDTO.SinGanancia)]
        [InlineData(16_001, RevisionPrecioDTO.BajoCosto)]
        [InlineData(9_000, RevisionPrecioDTO.BajoElCosto)]
        public void Avisos(int recibido, string? aviso) => Assert.Equal(aviso, Libro(recibido: recibido).Aviso);

        [Fact(DisplayName = "Si el costo o el precio cambiaron después, o está dado de baja, ya no se revisa")]
        public void Impedimentos()
        {
            foreach (var (libro, motivo) in new[]
            {
                (Libro(costoActual: 13_000m), RevisionPrecioDTO.OtroCosto),
                (Libro(precioActual: 19_200m), RevisionPrecioDTO.OtroPrecio),
                (Libro(activo: false), RevisionPrecioDTO.Inactivo),
            })
            {
                Assert.False(libro.SePuede);
                Assert.Equal((motivo, motivo), (libro.Impedimento, libro.Aviso));
                Assert.Null(libro.Proponer(100));
            }
        }

        [Fact(DisplayName = "El margen se mide sobre el precio de venta")]
        public void Margenes()
        {
            Assert.Equal(0.375m, RevisionPrecioDTO.Margen(10_000m, 16_000m));
            Assert.Equal(-0.25m, RevisionPrecioDTO.Margen(10_000m, 8_000m));
            Assert.Null(RevisionPrecioDTO.Margen(0m, 8_000m));
            Assert.Null(RevisionPrecioDTO.Margen(10_000m, 0m));
        }
    }
}
