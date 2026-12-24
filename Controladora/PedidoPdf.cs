using iTextSharp.text;
using iTextSharp.text.pdf;
using Modelo;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Controladora
{
    /// <summary>Lo que va en el pedido impreso. No incluye costos: son datos internos, no los que factura el proveedor.</summary>
    public sealed record DatosPedidoPdf(string Numero, DateTime Fecha, string Estado, string Proveedor, string? Cuit, string? Observaciones,
        DateTime? FechaPrometida, IReadOnlyList<(string Titulo, string? Codigo, int Cantidad, int Recibido)> Items);

    /// <summary>Pedido al proveedor en PDF, para imprimir, guardar o adjuntar al correo.</summary>
    public static class PedidoPdf
    {
        internal static readonly BaseColor Azul = new(52, 73, 94);

        /// <summary>iTextSharp lee los nombres de las fuentes en windows-1252, que .NET no trae registrada.</summary>
        static PedidoPdf() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        public static byte[] Crear(DatosPedidoPdf datos)
        {
            var (normal, negrita) = Fuentes();
            var texto = new Font(normal, 10);
            var encabezado = new Font(negrita, 10, Font.NORMAL, BaseColor.WHITE);

            using var salida = new MemoryStream();
            var doc = new Document(PageSize.A4, 40, 40, 40, 50);
            var writer = PdfWriter.GetInstance(doc, salida);
            writer.PageEvent = new Pagina(normal, negrita, $"Librería SCRIPTUM · Pedido {datos.Numero}", Marca(datos.Estado));
            doc.Open();

            doc.Add(new Paragraph($"Pedido {datos.Numero}", new Font(negrita, 18)));
            doc.Add(new Paragraph("Librería SCRIPTUM", new Font(normal, 10, Font.NORMAL, BaseColor.DARK_GRAY)) { SpacingAfter = 12 });
            doc.Add(new Paragraph($"Fecha: {datos.Fecha:dd/MM/yyyy}", texto));
            doc.Add(new Paragraph($"Proveedor: {datos.Proveedor}" + (datos.Cuit == null ? "" : $"   ·   CUIT {Proveedor.FormatearCuit(datos.Cuit)}"), texto));
            if (datos.FechaPrometida is DateTime prometida)
                doc.Add(new Paragraph($"Entrega prometida: {prometida:dd/MM/yyyy}", new Font(negrita, 10)));

            // Si ya llegó una parte hay que decirlo: con las cantidades del pedido solas, el proveedor mandaría todo de nuevo.
            bool parcial = datos.Estado == EstadoOrden.RecibidaParcial;
            var tabla = new PdfPTable(parcial ? 5 : 3) { WidthPercentage = 100, HeaderRows = 1, SpacingBefore = 14, SpacingAfter = 8 };
            tabla.SetWidths(parcial ? [43f, 21f, 12f, 12f, 12f] : new[] { 62f, 23f, 15f });
            foreach (string titulo in parcial ? ["Libro", "ISBN", "Cantidad", "Recibido", "Falta"] : new[] { "Libro", "ISBN", "Cantidad" })
                tabla.AddCell(new PdfPCell(new Phrase(titulo, encabezado))
                {
                    BackgroundColor = Azul, Padding = 6, HorizontalAlignment = titulo is "Libro" or "ISBN" ? Element.ALIGN_LEFT : Element.ALIGN_RIGHT,
                });
            foreach (var (titulo, codigo, cantidad, recibido) in datos.Items)
            {
                tabla.AddCell(new PdfPCell(new Phrase(titulo, texto)) { Padding = 5 });
                tabla.AddCell(new PdfPCell(new Phrase(codigo ?? "—", texto)) { Padding = 5 });
                foreach (int numero in parcial ? [cantidad, recibido, DetalleOrdenReposicion.Pendiente(cantidad, recibido)] : new[] { cantidad })
                    tabla.AddCell(new PdfPCell(new Phrase(numero.ToString(), texto)) { Padding = 5, HorizontalAlignment = Element.ALIGN_RIGHT });
            }
            doc.Add(tabla);

            int total = datos.Items.Sum(i => parcial ? DetalleOrdenReposicion.Pendiente(i.Cantidad, i.Recibido) : i.Cantidad);
            doc.Add(new Paragraph($"{(parcial ? "Falta entregar" : "Total")}: {total} {(total == 1 ? "unidad" : "unidades")}", new Font(negrita, 11)) { Alignment = Element.ALIGN_RIGHT });
            if (!string.IsNullOrWhiteSpace(datos.Observaciones))
            {
                doc.Add(new Paragraph("Observaciones", new Font(negrita, 10)) { SpacingBefore = 12 });
                doc.Add(new Paragraph(datos.Observaciones, texto));
            }

            doc.Close();
            return salida.ToArray();
        }

        /// <summary>Lo que hay que advertir para que nadie lo tome por un pedido vigente.</summary>
        private static string? Marca(string estado) => estado switch
        {
            EstadoOrden.Pendiente => "BORRADOR",
            EstadoOrden.Cancelada => "CANCELADA",
            _ => null,
        };

        internal static (BaseFont Normal, BaseFont Negrita) Fuentes() =>
            (Fuente("arial.ttf", BaseFont.HELVETICA), Fuente("arialbd.ttf", BaseFont.HELVETICA_BOLD));

        /// <summary>Arial incrustada: la Helvetica del PDF no tiene letras como la «ř» y las omite sin avisar.</summary>
        private static BaseFont Fuente(string archivo, string alternativa)
        {
            string ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), archivo);
            return File.Exists(ruta)
                ? BaseFont.CreateFont(ruta, BaseFont.IDENTITY_H, BaseFont.EMBEDDED)
                : BaseFont.CreateFont(alternativa, BaseFont.CP1252, BaseFont.NOT_EMBEDDED);
        }

        /// <summary>Pie numerado y, si corresponde, la marca arriba a la derecha de cada página.</summary>
        internal sealed class Pagina(BaseFont normal, BaseFont negrita, string pie, string? marca) : PdfPageEventHelper
        {
            public override void OnEndPage(PdfWriter writer, Document document)
            {
                float derecha = document.PageSize.Width - document.RightMargin;
                ColumnText.ShowTextAligned(writer.DirectContent, Element.ALIGN_RIGHT,
                    new Phrase($"{pie} · Página {writer.PageNumber}", new Font(normal, 8, Font.NORMAL, BaseColor.GRAY)), derecha, 28, 0);
                if (marca != null)
                    ColumnText.ShowTextAligned(writer.DirectContent, Element.ALIGN_RIGHT,
                        new Phrase(marca, new Font(negrita, 16, Font.NORMAL, new BaseColor(200, 40, 40))), derecha, document.PageSize.Height - 32, 0);
            }
        }
    }
}
