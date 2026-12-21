using Modelo;
using Xunit;

namespace Pruebas
{
    public class ConceptosCajaTests
    {
        [Fact(DisplayName = "Cada concepto pertenece a un solo tipo y tiene descripción")]
        public void CadaConceptoTieneTipoYDescripcion()
        {
            var ofrecidos = ConceptosCaja.De(TipoMovimientoCaja.Ingreso).Concat(ConceptosCaja.De(TipoMovimientoCaja.Egreso)).ToList();
            Assert.Equal(Enum.GetValues<ConceptoMovimientoCaja>().Order(), ofrecidos.Order());
            Assert.All(ofrecidos, c => Assert.False(string.IsNullOrWhiteSpace(ConceptosCaja.Describir(c))));
            Assert.Equal(TipoMovimientoCaja.Ingreso, ConceptosCaja.Tipo(ConceptoMovimientoCaja.Aporte));
            Assert.Equal(TipoMovimientoCaja.Egreso, ConceptosCaja.Tipo(ConceptoMovimientoCaja.PagoProveedor));
        }

        [Fact(DisplayName = "Sólo cambio y retiro se entienden sin detalle")]
        public void SoloCambioYRetiroNoExigenDetalle() =>
            Assert.Equal(new[] { ConceptoMovimientoCaja.Cambio, ConceptoMovimientoCaja.Retiro },
                Enum.GetValues<ConceptoMovimientoCaja>().Where(c => !ConceptosCaja.ExigeDetalle(c)));
    }
}
