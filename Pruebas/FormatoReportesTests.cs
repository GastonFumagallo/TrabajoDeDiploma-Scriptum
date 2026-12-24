using Controladora;
using Modelo;
using Xunit;

namespace Pruebas
{
    public class FormatoReportesTests
    {
        [Fact(DisplayName = "Un número que no se sabe se muestra con un guion, no vacío ni 0 %")]
        public void SinDato()
        {
            Assert.Equal("—", ExportadorReportes.FormatearValor(null, FormatoValor.Porcentaje));
            Assert.Equal("—", ExportadorReportes.FormatearValor(null, FormatoValor.Entero));
            Assert.Equal("", ExportadorReportes.FormatearValor(null, FormatoValor.Fecha));
            Assert.StartsWith("0", ExportadorReportes.FormatearValor(0m, FormatoValor.Porcentaje));
        }
    }
}
