using Modelo;
using Modelo.EstadosOrden;

namespace Vista
{
    /// <summary>Qué respondió el proveedor a una devolución. No guarda nada: deja lo cargado para que lo registre quien la abrió.</summary>
    public sealed class DlgRespuestaDevolucion : Form
    {
        private readonly RadioButton rbRepuso = Opcion("La repuso: los libros vuelven a entrar al stock");
        private readonly RadioButton rbAcredito = Opcion("La acreditó con una nota de crédito");
        private readonly RadioButton rbRechazo = Opcion("La rechazó");
        private readonly TextBox txtNota = new() { Width = 220, MaxLength = DevolucionProveedor.MaximoNotaCredito };
        private readonly NumericUpDown numImporte = new()
        {
            Width = 170, DecimalPlaces = 2, ThousandsSeparator = true, Maximum = 999_999_999m, TextAlign = HorizontalAlignment.Right,
        };
        private readonly TextBox txtMotivo = new() { Width = 430, Height = 64, Multiline = true, MaxLength = EstadoOrdenBase.MaximoMotivo };
        private readonly CheckBox chkVuelven = new() { Text = "Los libros vuelven al stock (se pueden vender)", AutoSize = true };
        private readonly TableLayoutPanel credito, rechazo;
        private readonly Button btnAceptar = new() { Text = "Guardar", Size = new Size(120, 40), DialogResult = DialogResult.OK };

        /// <summary>Uno de <see cref="EstadoDevolucionProveedor"/>.</summary>
        public string Respuesta => rbRepuso.Checked ? EstadoDevolucionProveedor.Repuesta
            : rbAcredito.Checked ? EstadoDevolucionProveedor.Acreditada : EstadoDevolucionProveedor.Rechazada;
        public string NotaCredito => txtNota.Text.Trim();
        public decimal Importe => numImporte.Value;
        public string MotivoRechazo => txtMotivo.Text.Trim();
        public bool VuelvenAlStock => chkVuelven.Checked;

        public DlgRespuestaDevolucion(DevolucionProveedorDTO devolucion)
        {
            Text = $"Respuesta del proveedor a {devolucion.Numero}";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            numImporte.Value = devolucion.Total;
            // Un libro fallado no se puede vender: si vuelve, se marca a propósito.
            chkVuelven.Checked = devolucion.MotivoCodigo != MotivoDevolucionProveedor.Fallado;

            credito = Datos(("Nota de crédito N°", txtNota), ("Importe acreditado", numImporte));
            rechazo = Datos(("Motivo", txtMotivo), ("", chkVuelven));

            var btnCancelar = new Button { Text = "Cancelar", Size = new Size(120, 40), DialogResult = DialogResult.Cancel };
            var pie = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 12, 0, 0) };
            pie.Controls.AddRange([btnCancelar, btnAceptar]);

            var cuerpo = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(16) };
            cuerpo.Controls.Add(new Label
            {
                Text = $"{devolucion.Proveedor}: {devolucion.Unidades} unidad(es), {devolucion.Total:C2} a costo.", AutoSize = true, Margin = new Padding(3, 0, 3, 10),
            });
            cuerpo.Controls.AddRange([rbRepuso, rbAcredito, credito, rbRechazo, rechazo, pie]);
            Controls.Add(cuerpo);
            AcceptButton = btnAceptar;
            CancelButton = btnCancelar;

            foreach (var rb in new[] { rbRepuso, rbAcredito, rbRechazo }) rb.CheckedChanged += (_, _) => Actualizar();
            txtNota.TextChanged += (_, _) => Actualizar();
            txtMotivo.TextChanged += (_, _) => Actualizar();
            numImporte.ValueChanged += (_, _) => Actualizar();
            Actualizar();
        }

        private void Actualizar()
        {
            credito.Enabled = rbAcredito.Checked;
            rechazo.Enabled = rbRechazo.Checked;
            btnAceptar.Enabled = rbRepuso.Checked
                || rbAcredito.Checked && NotaCredito.Length > 0 && Importe > 0
                || rbRechazo.Checked && MotivoRechazo.Length >= EstadoOrdenBase.MinimoMotivo;
        }

        private static RadioButton Opcion(string texto) => new() { Text = texto, AutoSize = true, Margin = new Padding(3, 6, 3, 3) };

        private static TableLayoutPanel Datos(params (string Titulo, Control Campo)[] filas)
        {
            var tabla = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(26, 0, 3, 6) };
            foreach (var (titulo, campo) in filas)
            {
                tabla.Controls.Add(new Label { Text = titulo, AutoSize = true, Margin = new Padding(3, 7, 10, 3) });
                tabla.Controls.Add(campo);
            }
            return tabla;
        }
    }
}
