using Controladora;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.parser;
using Modelo;
using Xunit;

namespace Pruebas
{
    /// <summary>El pedido en PDF se lee de vuelta: lo que importa es lo que va a ver el proveedor.</summary>
    public class PedidoPdfTests
    {
        private static DatosPedidoPdf Datos(string estado = EstadoOrden.Solicitada, DateTime? prometida = null,
            string? observaciones = null, params (string, string?, int, int)[] items) => new("OC-000123", new DateTime(2026, 12, 13), estado,
                "Distribuidora Sur", "30712345612", observaciones, prometida,
                items.Length > 0 ? items : [("Rayuela", "9789500401234", 10, 0), ("Dvořák, una biografía", null, 4, 0)]);

        private static List<string> Paginas(DatosPedidoPdf datos)
        {
            var lector = new PdfReader(PedidoPdf.Crear(datos));
            try { return Enumerable.Range(1, lector.NumberOfPages).Select(p => PdfTextExtractor.GetTextFromPage(lector, p)).ToList(); }
            finally { lector.Close(); }
        }

        private static string Texto(DatosPedidoPdf datos) => string.Join("\n", Paginas(datos));

        [Fact(DisplayName = "Muestra número, fecha, proveedor, libros, total y fecha prometida, sin precios")]
        public void Contenido()
        {
            string t = Texto(Datos(prometida: new DateTime(2026, 12, 20), observaciones: "Entregar por la mañana"));
            foreach (string esperado in new[] { "OC-000123", "13/12/2026", "Distribuidora Sur", "30-71234561-2", "Rayuela", "9789500401234", "10",
                         "Dvořák, una biografía", "Total: 14 unidades", "Entrega prometida: 20/12/2026", "Entregar por la mañana" })
                Assert.Contains(esperado, t);
            Assert.DoesNotContain("$", t);
        }

        [Fact(DisplayName = "Sin fecha prometida ni observaciones, esas líneas no aparecen")]
        public void SinDatosOpcionales()
        {
            string t = Texto(Datos());
            Assert.DoesNotContain("Entrega prometida", t);
            Assert.DoesNotContain("Observaciones", t);
        }

        [Fact(DisplayName = "Si ya llegó una parte dice lo recibido y lo que falta, para que no manden todo de nuevo")]
        public void RecibidaEnParte()
        {
            string t = Texto(Datos(EstadoOrden.RecibidaParcial, items: [("Rayuela", "9789500401234", 10, 6), ("Ficciones", null, 4, 5)]));
            foreach (string esperado in new[] { "Recibido", "Falta", "Rayuela 9789500401234 10 6 4", "Ficciones — 4 5 0", "Falta entregar: 4 unidades" })
                Assert.Contains(esperado, t);
            Assert.DoesNotContain("Total:", t);
            Assert.DoesNotContain("Falta", Texto(Datos()));
        }

        [Theory(DisplayName = "Un borrador y una cancelada lo dicen; un pedido en curso no lleva marca")]
        [InlineData(EstadoOrden.Pendiente, "BORRADOR")]
        [InlineData(EstadoOrden.Cancelada, "CANCELADA")]
        [InlineData(EstadoOrden.Solicitada, null)]
        [InlineData(EstadoOrden.RecibidaParcial, null)]
        [InlineData(EstadoOrden.Recibida, null)]
        public void Marca(string estado, string? marca)
        {
            string t = Texto(Datos(estado));
            foreach (string m in new[] { "BORRADOR", "CANCELADA" })
                Assert.Equal(m == marca, t.Contains(m));
        }

        [Fact(DisplayName = "Con muchos libros usa varias páginas, repite el encabezado y no pierde ninguno")]
        public void VariasPaginas()
        {
            var paginas = Paginas(Datos(EstadoOrden.Pendiente, items: Enumerable.Range(1, 200).Select(i => ($"Libro-{i:D3}", (string?)null, 1, 0)).ToArray()));
            Assert.True(paginas.Count > 1);
            Assert.All(paginas, p => { Assert.Contains("ISBN", p); Assert.Contains("BORRADOR", p); });
            string todo = string.Join("\n", paginas);
            Assert.All(Enumerable.Range(1, 200), i => Assert.Contains($"Libro-{i:D3}", todo));
            Assert.Contains("Total: 200 unidades", todo);
        }
    }
}
