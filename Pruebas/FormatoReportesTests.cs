using Controladora;
using Modelo;
using Xunit;

namespace Pruebas
{
    public class FormatoReportesTests
    {
        [Fact(DisplayName = "Un porcentaje que no se puede calcular se muestra con un guion, no vacío ni 0 %")]
        public void PorcentajeSinDato()
        {
            Assert.Equal("—", ExportadorReportes.FormatearValor(null, FormatoValor.Porcentaje));
            Assert.Equal("", ExportadorReportes.FormatearValor(null, FormatoValor.Fecha));
            Assert.StartsWith("0", ExportadorReportes.FormatearValor(0m, FormatoValor.Porcentaje));
        }
    }
}
