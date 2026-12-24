using Modelo;
using Xunit;

namespace Pruebas
{
    /// <summary>Cuánto tarda un proveedor según lo que tardó cada orden, la última recibida primero.</summary>
    public class PlazoRealTests
    {
        [Theory(DisplayName = "Es el valor del medio; entre dos, se redondea hacia arriba")]
        [InlineData(new[] { 12, 9, 15 }, 12, 9, 15)]
        [InlineData(new[] { 5, 60, 6 }, 6, 5, 60)]        // un atraso excepcional no lo mueve
        [InlineData(new[] { 4, 5, 8, 7 }, 6, 4, 8)]
        [InlineData(new[] { 4, 5, 6, 7 }, 6, 4, 7)]       // 5,5
        [InlineData(new[] { 0, 0, 1 }, 1, 1, 1)]          // el mismo día cuenta 1
        public void Medio(int[] dias, int medio, int menor, int mayor) =>
            Assert.Equal(new PlazoReal(medio, menor, mayor, dias.Length), PlazoReal.Medir(dias));

        [Fact(DisplayName = "Con menos de tres órdenes no se sabe")]
        public void Pocas()
        {
            Assert.Null(PlazoReal.Medir([]));
            Assert.Null(PlazoReal.Medir([5, 5]));
        }

        [Fact(DisplayName = "Mira sólo las últimas diez")]
        public void Ultimas() =>
            Assert.Equal(new PlazoReal(3, 3, 3, 10), PlazoReal.Medir(Enumerable.Repeat(3, 10).Concat([90, 90, 90])));

        [Fact(DisplayName = "No supera el mayor plazo que se puede cargar")]
        public void Tope() => Assert.Equal(Proveedor.MaximoPlazoEntrega, PlazoReal.Medir([400, 500, 600])!.Dias);

        [Fact(DisplayName = "Texto de la ficha")]
        public void Texto()
        {
            Assert.Equal("Tarda 12 días (entre 9 y 15, en 7 órdenes)", new PlazoReal(12, 9, 15, 7).ToString());
            Assert.Equal("Tarda 1 día (siempre igual, en 3 órdenes)", new PlazoReal(1, 1, 1, 3).ToString());
        }

        [Theory(DisplayName = "Las sugerencias usan el plazo cargado y avisan si tarda más; sin uno cargado, usan el real")]
        [InlineData(5, 12, 5, "Plazo cargado: 5 días; tarda 12.")]
        [InlineData(12, 12, 12, null)]
        [InlineData(15, 12, 15, null)]
        [InlineData(5, null, 5, null)]
        [InlineData(null, 12, 12, "Sin plazo cargado: tarda 12 días.")]
        [InlineData(null, null, null, null)]
        public void EnSugerencias(int? cargado, int? real, int? usado, string? aviso)
        {
            var s = new SugerenciaParametrosDTO { PlazoEntregaDias = cargado, PlazoReal = real is int r ? new(r, r, r, 3) : null };
            Assert.Equal((usado, aviso), (s.PlazoUsado, s.AvisoPlazo));
        }
    }
}
