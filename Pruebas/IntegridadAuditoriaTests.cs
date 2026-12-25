using Controladora;
using Xunit;

namespace Pruebas
{
    /// <summary>El texto del que sale la huella de un registro tiene que ser distinto para contenidos distintos.</summary>
    public class IntegridadAuditoriaTests
    {
        [Fact(DisplayName = "Correr texto de un campo al siguiente cambia la huella")]
        public void SinAmbiguedad()
        {
            Assert.NotEqual(IntegridadAuditoria.Canonico("ab", "c"), IntegridadAuditoria.Canonico("a", "bc"));
            Assert.NotEqual(IntegridadAuditoria.Canonico("1:a", ""), IntegridadAuditoria.Canonico("", "1:a"));
        }

        [Fact(DisplayName = "Un campo vacío no es lo mismo que uno sin dato")]
        public void VacioYNulo() => Assert.NotEqual(IntegridadAuditoria.Canonico(""), IntegridadAuditoria.Canonico((string?)null));

        [Fact(DisplayName = "No depende del idioma de la PC")]
        public void SinIdioma()
        {
            object?[] campos = [new DateTime(2026, 12, 25, 9, 5, 1, 7), -1234, true];
            var antes = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new("es-AR");
                var uno = IntegridadAuditoria.Canonico(campos);
                System.Globalization.CultureInfo.CurrentCulture = new("ar-SA");
                Assert.Equal(uno, IntegridadAuditoria.Canonico(campos));
                Assert.Contains("2026-12-25T09:05:01.0070000", uno);
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = antes; }
        }
    }
}
