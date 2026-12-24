using Modelo;
using Modelo.EstadosOrden;

namespace Vista
{
    /// <summary>Datos de una nota de crédito que no viene de una devolución. No guarda nada: lo registra quien la abrió.</summary>
    public sealed class DlgNotaCredito : Form
    {
        private readonly TextBox txtNumero = new() { Width = 240, MaxLength = DevolucionProveedor.MaximoNotaCredito };
        private readonly DateTimePicker dtFecha = new() { Format = DateTimePickerFormat.Short, Width = 150 };
        private readonly NumericUpDown numImporte = new()
        {
            Width = 170, DecimalPlaces = 2, ThousandsSeparator = true, Maximum = 999_999_999m, TextAlign = HorizontalAlignment.Right,
        };
        private readonly TextBox txtMotivo = new() { Width = 430, Height = 64, Multiline = true, MaxLength = EstadoOrdenBase.MaximoMotivo };
        private readonly Button btnAceptar = new() { Text = "Guardar", Size = new Size(120, 40), DialogResult = DialogResult.OK };

        public string Numero => txtNumero.Text.Trim();
        public DateTime Fecha => dtFecha.Value.Date;
        public decimal Importe => numImporte.Value;
        public string Motivo => txtMotivo.Text.Trim();

        public DlgNotaCredito(string proveedor)
        {
            Text = $"Nota de crédito de {proveedor}";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            dtFecha.MaxDate = DateTime.Today;

            var datos = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
            foreach (var (titulo, campo) in new (string, Control)[] { ("Número", txtNumero), ("Fecha", dtFecha), ("Importe", numImporte), ("Motivo", txtMotivo) })
            {
                datos.Controls.Add(new Label { Text = titulo, AutoSize = true, Margin = new Padding(3, 7, 10, 3) });
                datos.Controls.Add(campo);
            }
            var btnCancelar = new Button { Text = "Cancelar", Size = new Size(120, 40), DialogResult = DialogResult.Cancel };
            var pie = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 12, 0, 0) };
            pie.Controls.AddRange([btnCancelar, btnAceptar]);
            var cuerpo = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(16) };
            cuerpo.Controls.AddRange(
            [
                new Label { Text = "La de una devolución no se carga acá: se crea sola al acreditarla.", AutoSize = true, Margin = new Padding(3, 0, 3, 10) },
                datos, pie,
            ]);
            Controls.Add(cuerpo);
            CancelButton = btnCancelar;

            txtNumero.TextChanged += (_, _) => Actualizar();
            txtMotivo.TextChanged += (_, _) => Actualizar();
            numImporte.ValueChanged += (_, _) => Actualizar();
            numImporte.Enter += (_, _) => numImporte.Select(0, numImporte.Text.Length);
            Actualizar();
        }

        private void Actualizar() => btnAceptar.Enabled = Numero.Length > 0 && Importe > 0 && Motivo.Length >= EstadoOrdenBase.MinimoMotivo;
    }
}
