using Modelo;
using static Vista.DlgFechaOrden;

namespace Vista
{
    /// <summary>Muestra a quién y qué se le va a mandar antes de reenviar un pedido o reclamar lo que falta, y deja agregar una nota.</summary>
    internal static class DlgEnviarCorreo
    {
        /// <param name="tipo">Ver <see cref="TipoEnvioOrden"/>.</param>
        public static (bool Enviar, string? Nota) Pedir(IWin32Window owner, OrdenReposicionDetalleDTO orden, string email, string tipo)
        {
            bool reclamo = tipo == TipoEnvioOrden.Reclamo;
            using var dlg = Ventana($"{(reclamo ? "Reclamar lo pendiente de" : "Enviar")} {orden.Numero}", 422);

            var libros = new ListBox { Location = new Point(Margen, 90), Size = new Size(Ancho - 2 * Margen, 124), SelectionMode = SelectionMode.None, HorizontalScrollbar = true };
            foreach (var item in orden.Items.Where(i => !reclamo || i.Pendiente > 0))
                libros.Items.Add(reclamo ? $"{item.Pendiente} × {item.Titulo}"
                    : $"{item.CantidadPedida} × {item.Titulo}" + (item.YaRecibida > 0 ? $"   (ya se recibieron {item.YaRecibida})" : ""));
            var nota = new TextBox { Location = new Point(Margen, 252), Size = new Size(Ancho - 2 * Margen, 100), Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, MaxLength = EnvioOrden.MaximoNota };
            dlg.Controls.AddRange(
            [
                Texto($"Se envía a {email}", 14, 24),
                Texto(reclamo
                    ? $"Va sólo lo que falta. Estaba prometido para el {orden.FechaPrometida:dd/MM/yyyy}: {FrmOrdenReposicion.DiasDeAtraso(orden.DiasAtraso)}."
                    : "Va el pedido completo, con el PDF adjunto" + (orden.Items.Any(i => i.YaRecibida > 0) ? ". El correo aclara lo que ya se recibió." : "."), 38, 46),
                libros,
                Texto("Nota para el proveedor (opcional):", 226, 24),
                nota,
            ]);
            Pie(dlg, [Boton(reclamo ? "Enviar reclamo" : "Enviar pedido", DialogResult.OK, 150)]);   // sin AcceptButton: Enter en la nota no lo manda

            return dlg.ShowDialog(owner) == DialogResult.OK ? (true, nota.Text) : (false, null);
        }
    }
}
