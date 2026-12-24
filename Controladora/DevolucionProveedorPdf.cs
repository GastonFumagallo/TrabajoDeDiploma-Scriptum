using iTextSharp.text;
using iTextSharp.text.pdf;
using Modelo;
using System.IO;

namespace Controladora
{
    /// <summary>
    /// Comprobante de una devolución, para entregarlo con los libros. Lleva los costos, a diferencia del pedido: son los que el
    /// proveedor facturó en cada entrega, y con ellos se reclama la nota de crédito.
    /// </summary>
    public static class DevolucionProveedorPdf
    {
        public static byte[] Crear(DevolucionProveedorDTO d)
        {
            var (normal, negrita) = PedidoPdf.Fuentes();
            var texto = new Font(normal, 10);
            var encabezado = new Font(negrita, 10, Font.NORMAL, BaseColor.WHITE);

            using var salida = new MemoryStream();
            var doc = new Document(PageSize.A4, 40, 40, 40, 50);
            PdfWriter.GetInstance(doc, salida).PageEvent = new PedidoPdf.Pagina(normal, negrita, $"Librería SCRIPTUM · Devolución {d.Numero}",
                d.EstadoCodigo == EstadoDevolucionProveedor.Anulada ? "ANULADA" : null);
            doc.Open();

            doc.Add(new Paragraph($"Devolución {d.Numero}", new Font(negrita, 18)));
            doc.Add(new Paragraph("Librería SCRIPTUM", new Font(normal, 10, Font.NORMAL, BaseColor.DARK_GRAY)) { SpacingAfter = 12 });
            doc.Add(new Paragraph($"Fecha: {d.Fecha:dd/MM/yyyy}", texto));
            doc.Add(new Paragraph($"Proveedor: {d.Proveedor}" + (d.Cuit == null ? "" : $"   ·   CUIT {Proveedor.FormatearCuit(d.Cuit)}"), texto));
            doc.Add(new Paragraph($"Motivo: {d.Motivo}", new Font(negrita, 10)));

            var tabla = new PdfPTable(5) { WidthPercentage = 100, HeaderRows = 1, SpacingBefore = 14, SpacingAfter = 8 };
            tabla.SetWidths([32f, 30f, 11f, 13f, 14f]);
            Celdas([("Libro", false), ("Entrega", false), ("Cantidad", true), ("Costo", true), ("Subtotal", true)], encabezado, PedidoPdf.Azul);
            foreach (var l in d.Lineas)
                Celdas([(l.Codigo == null ? l.Titulo : $"{l.Titulo}\nISBN {l.Codigo}", false), (l.Entrega, false), (l.Cantidad.ToString(), true),
                    (l.Costo.ToString("N2"), true), (l.Subtotal.ToString("N2"), true)], texto, null);
            doc.Add(tabla);

            doc.Add(new Paragraph($"Total: {d.Unidades} {(d.Unidades == 1 ? "unidad" : "unidades")}   ·   $ {d.Total:N2}", new Font(negrita, 11)) { Alignment = Element.ALIGN_RIGHT });
            if (d.Observaciones != null)
            {
                doc.Add(new Paragraph("Observaciones", new Font(negrita, 10)) { SpacingBefore = 12 });
                doc.Add(new Paragraph(d.Observaciones, texto));
            }
            doc.Add(new Paragraph("Recibió por el proveedor (firma, aclaración y fecha): ______________________________", texto) { SpacingBefore = 50 });

            doc.Close();
            return salida.ToArray();

            void Celdas((string Texto, bool Derecha)[] celdas, Font fuente, BaseColor? fondo)
            {
                foreach (var (contenido, derecha) in celdas)
                    tabla.AddCell(new PdfPCell(new Phrase(contenido, fuente))
                    {
                        Padding = 5, BackgroundColor = fondo, HorizontalAlignment = derecha ? Element.ALIGN_RIGHT : Element.ALIGN_LEFT,
                    });
            }
        }
    }
}
