using Modelo;
using Modelo.EstadosOrden;

namespace Vista
{
    /// <summary>
    /// Ventanas que piden la fecha prometida de una orden: al emitirla y al cambiarla. No guardan nada; devuelven lo elegido,
    /// o null si se canceló. Las reglas definitivas las aplica el estado de la orden.
    /// </summary>
    internal static class DlgFechaOrden
    {
        internal const int Ancho = 520, Margen = 16;

        /// <summary>Confirma la emisión: por correo o por otro medio, con la fecha propuesta según el plazo del proveedor.</summary>
        public static (bool EnviarEmail, DateTime? Fecha)? Emitir(IWin32Window owner, string numero, ProveedorContactoDTO proveedor)
        {
            bool tieneEmail = !string.IsNullOrWhiteSpace(proveedor.Email);
            using var dlg = Ventana($"Emitir {numero}", 262);
            int? plazo = proveedor.PlazoEntregaDias ?? proveedor.PlazoReal?.Dias;
            var fecha = Fecha(DateTime.Today, DateTime.Today.AddDays(plazo ?? 0), 88);
            fecha.ShowCheckBox = true;
            fecha.Checked = plazo != null;   // sin plazo no se inventa una fecha: se tilda si se sabe

            dlg.Controls.AddRange(
            [
                Texto($"Proveedor: {proveedor}", 14, 40),
                Texto("¿Para cuándo prometió la entrega? Destilde la casilla si no se sabe.", 60, 24),
                fecha,
                Texto((proveedor.PlazoEntregaDias, proveedor.PlazoReal) switch
                {
                    (int cargado, { } real) => $"Propuesta según su plazo cargado: {PlazoReal.EnDias(cargado)}. Tarda {real.Dias} (entre {real.Menor} y {real.Mayor}).",
                    (int cargado, null) => $"Propuesta según su plazo cargado: {PlazoReal.EnDias(cargado)}.",
                    (null, { } real) => $"Propuesta sin plazo cargado. {real}.",
                    _ => "El proveedor no tiene un plazo cargado ni entregas suficientes.",
                }, 122, 28),
                Texto(tieneEmail ? $"El correo se envía a {proveedor.Email}."
                    : "No tiene email cargado: se marca como solicitada porque se pidió por otro medio.", 152, 40),
            ]);

            var correo = Boton("Enviar por correo", DialogResult.Yes, 150);
            var marcar = Boton("Marcar como solicitada", DialogResult.No, 200);
            Pie(dlg, tieneEmail ? [correo, marcar] : [marcar]);
            dlg.AcceptButton = tieneEmail ? correo : marcar;

            var r = dlg.ShowDialog(owner);
            return r is DialogResult.Yes or DialogResult.No
                ? (r == DialogResult.Yes, fecha.Checked ? fecha.Value.Date : null)
                : null;
        }

        /// <summary>Reprograma la entrega, con motivo; o carga la fecha por primera vez, sin motivo.</summary>
        public static (DateTime Fecha, string? Motivo)? Cambiar(IWin32Window owner, OrdenReposicionDetalleDTO orden)
        {
            bool primera = orden.FechaPrometida == null;
            using var dlg = Ventana($"{(primera ? "Cargar" : "Cambiar")} fecha de {orden.Numero}", primera ? 160 : 296);
            // La primera puede ser pasada: así una orden vieja figura con el atraso que ya tiene.
            var minima = primera ? orden.FechaPedido.Date : DateTime.Today;
            var fecha = Fecha(minima, orden.FechaPrometida is DateTime actual && actual > DateTime.Today ? actual : DateTime.Today, 44);
            var aceptar = Boton("Aceptar", DialogResult.OK, 110);
            dlg.Controls.Add(Texto(primera ? "¿Para cuándo prometió la entrega el proveedor?"
                : $"Estaba prometida para el {orden.FechaPrometida:dd/MM/yyyy}. Nueva fecha:", 14, 24));
            dlg.Controls.Add(fecha);

            var motivo = new TextBox
            {
                Location = new Point(Margen, 112), Size = new Size(Ancho - 2 * Margen, 104), Multiline = true, MaxLength = EstadoOrdenBase.MaximoMotivo,
            };
            if (!primera)
            {
                dlg.Controls.AddRange([Texto("Motivo del cambio (obligatorio):", 84, 24), motivo]);
                void Validar() => aceptar.Enabled = motivo.Text.Trim().Length >= EstadoOrdenBase.MinimoMotivo && fecha.Value.Date != orden.FechaPrometida;
                motivo.TextChanged += (_, _) => Validar();
                fecha.ValueChanged += (_, _) => Validar();
                Validar();
            }
            Pie(dlg, [aceptar]);
            dlg.AcceptButton = aceptar;

            return dlg.ShowDialog(owner) == DialogResult.OK ? (fecha.Value.Date, primera ? null : motivo.Text.Trim()) : null;
        }

        internal static Form Ventana(string titulo, int alto) => new()
        {
            Text = titulo,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(Ancho, alto),
        };

        internal static Label Texto(string texto, int y, int alto) => new()
        {
            Text = texto, Location = new Point(Margen, y), Size = new Size(Ancho - 2 * Margen, alto), AutoEllipsis = true,
        };

        private static DateTimePicker Fecha(DateTime minima, DateTime valor, int y) => new()
        {
            Format = DateTimePickerFormat.Short, MinDate = minima, Value = valor, Location = new Point(Margen, y), Size = new Size(170, 27),
        };

        internal static Button Boton(string texto, DialogResult resultado, int ancho) => new()
        {
            Text = texto, DialogResult = resultado, Size = new Size(ancho, 38),
        };

        internal static void Pie(Form dlg, Button[] botones)
        {
            var cancelar = Boton("Cancelar", DialogResult.Cancel, 100);
            var pie = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            pie.Controls.Add(cancelar);
            pie.Controls.AddRange(botones.Reverse().ToArray());
            dlg.Controls.Add(pie);
            dlg.CancelButton = cancelar;
        }
    }
}
