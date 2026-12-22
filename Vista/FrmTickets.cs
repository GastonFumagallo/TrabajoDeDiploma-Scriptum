using System.Drawing.Printing;
using Controladora;
using Modelo;

namespace Vista
{
    /// <summary>
    /// Comprobante de una venta, de una devolución o de un cobro, en pantalla e impreso. El texto y el reparto en páginas los arma
    /// <see cref="ComponedorTicket"/>; acá sólo se muestra y se dibuja.
    /// </summary>
    public partial class FrmTickets : Form
    {
        private const int AnchoPantalla = 40;      // caracteres
        private const int LadoLogo = 100;          // centésimas de pulgada, como todo el dibujo de la impresión
        private const int EspacioLogo = 120;

        private readonly Func<int, IReadOnlyList<LineaTicket>>? componer;   // renglones según el ancho en caracteres

        // Impresión en curso: se arman en la primera página y BeginPrint las descarta (la vista previa puede repetirla).
        private IReadOnlyList<IReadOnlyList<LineaTicket>>? paginas;
        private int paginaActual;
        private bool conLogo;

        public FrmTickets()
        {
            InitializeComponent();
        }

        public FrmTickets(TicketVentaDTO ticket) : this(ancho => ComponedorTicket.Componer(ticket, ancho)) { }

        public FrmTickets(TicketDevolucionDTO ticket) : this(ancho => ComponedorTicket.Componer(ticket, ancho)) { }

        public FrmTickets(ReciboCobroDTO recibo) : this(ancho => ComponedorTicket.Componer(recibo, ancho)) { }

        private FrmTickets(Func<int, IReadOnlyList<LineaTicket>> componer) : this()
        {
            this.componer = componer;
            MostrarTicket();
        }

        /// <summary>
        /// Agranda el comprobante y la ventana para que el ticket se lea completo sin desplazarse,
        /// sin superar el área de trabajo de la pantalla (si no entra, queda la barra de desplazamiento).
        /// </summary>
        private void AjustarAltoAlTicket()
        {
            int lineas = rtbTicket.Lines.Length + 1;
            int altoTexto = lineas * TextRenderer.MeasureText("Xg", rtbTicket.Font).Height + 12;
            int extra = altoTexto - rtbTicket.ClientSize.Height;
            if (extra <= 0) return;

            var area = Screen.FromControl(this).WorkingArea;
            int maximo = area.Height - Height;
            extra = Math.Min(extra, Math.Max(0, maximo));
            if (extra == 0) return;

            Height += extra;
            rtbTicket.Height += extra;
            btnImprimir.Top += extra;
            if (Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
        }

        private void MostrarTicket()
        {
            rtbTicket.Font = new Font("Consolas", 12);
            rtbTicket.Lines = componer!(AnchoPantalla)
                .Select(l => l.Centrada ? new string(' ', (AnchoPantalla - l.Texto.Length) / 2) + l.Texto : l.Texto)
                .ToArray();
            AjustarAltoAlTicket();
        }

        #region Impresión

        private void printDocument1_BeginPrint(object sender, PrintEventArgs e)
        {
            paginas = null;
            paginaActual = 0;
        }

        private void printDocument1_PrintPage(object sender, PrintPageEventArgs e)
        {
            if (componer == null || e.Graphics is not Graphics g) return;

            using var normal = new Font("Consolas", 11);
            using var negrita = new Font("Consolas", 12, FontStyle.Bold);
            using var titulo = new Font("Arial", 18, FontStyle.Bold);
            using var formato = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap };
            using var centrado = new StringFormat(formato) { Alignment = StringAlignment.Center };

            var area = e.MarginBounds;
            float alto = normal.GetHeight(g) * 1.2f;
            paginas ??= ArmarPaginas(componer, area, alto, g.MeasureString(new string('0', 50), normal, PointF.Empty, formato).Width / 50);

            if (paginaActual == 0 && conLogo)
                g.DrawImage(Properties.Resources.scriptumLogo, area.Left + (area.Width - LadoLogo) / 2, area.Top, LadoLogo, LadoLogo);

            float y = area.Top;
            foreach (var linea in paginas[paginaActual])
            {
                var fuente = linea.Estilo switch
                {
                    EstiloLinea.Titulo or EstiloLinea.Anulado => titulo,
                    EstiloLinea.Total => negrita,
                    _ => normal,
                };
                var color = linea.Estilo == EstiloLinea.Anulado ? Brushes.Red : Brushes.Black;
                if (linea.Centrada)
                    g.DrawString(linea.Texto, fuente, color, area.Left + area.Width / 2f, y, centrado);
                else
                    g.DrawString(linea.Texto, fuente, color, area.Left, y, formato);
                y += alto;
            }

            if (paginaActual > 0)
                g.DrawString($"Página {paginaActual + 1}", normal, Brushes.Black, area.Left + area.Width / 2f, area.Bottom - alto, centrado);

            paginaActual++;
            e.HasMorePages = paginaActual < paginas.Count;
        }

        /// <summary>
        /// Reserva el último renglón para el número de página y, al principio, los que ocupa el logo
        /// (en un papel donde el logo no deja lugar al texto, no se imprime).
        /// </summary>
        private IReadOnlyList<IReadOnlyList<LineaTicket>> ArmarPaginas(Func<int, IReadOnlyList<LineaTicket>> componer, Rectangle area, float alto, float anchoCaracter)
        {
            int renglones = Math.Max(1, (int)(area.Height / alto) - 1);
            int renglonesLogo = (int)Math.Ceiling(EspacioLogo / alto);
            conLogo = renglonesLogo < renglones / 2;

            var lineas = Enumerable.Repeat(new LineaTicket(""), conLogo ? renglonesLogo : 0)
                .Concat(componer((int)(area.Width / anchoCaracter)));
            return ComponedorTicket.Paginar(lineas.ToList(), renglones);
        }

        private void btnImprimir_Click(object sender, EventArgs e)
        {
            try
            {
                using (PrintPreviewDialog preview = new PrintPreviewDialog())
                {
                    preview.Document = printDocument1;
                    preview.ShowDialog();
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                MessageBox.Show("La impresión fue cancelada.", "Impresión", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        #endregion

        private void btnCancelar_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
