using Modelo;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>Tarjeta del inicio con lo que la reposición tiene pendiente. Cada renglón lleva a la parte de Inventario que lo resuelve.</summary>
    public sealed class PanelAvisos : Panel
    {
        private readonly Label lblTitulo = new() { Text = "Reposición", AutoSize = true, Font = ScriptumTheme.FuenteSubtitulo };

        public event Action<DestinoInventario>? Elegido;

        public PanelAvisos()
        {
            Visible = false;
            Controls.Add(lblTitulo);
        }

        /// <summary>Muestra los avisos. Sin avisos, la tarjeta no aparece.</summary>
        public void Mostrar(IReadOnlyList<AvisoInicio> avisos)
        {
            Armar(avisos.Select(a =>
            {
                var ver = new LinkLabel { Text = "Ver", AutoSize = true, Font = ScriptumTheme.FuenteBoton, Anchor = AnchorStyles.Top | AnchorStyles.Right, AccessibleName = $"Ver {a.Texto}" };
                ver.LinkClicked += (_, _) => Elegido?.Invoke(a.Destino);
                return (Renglon(a.Texto), (Control?)ver);
            }));
            Visible = avisos.Count > 0;
        }

        /// <summary>No se pudieron consultar: se dice acá, sin interrumpir a quien recién entra.</summary>
        public void MostrarError()
        {
            Armar([(Renglon("No se pudieron cargar los avisos. Volvé a entrar a Inicio para reintentar."), null)]);
            Visible = true;
        }

        private static Label Renglon(string texto) => new() { Text = texto, AutoSize = true, Font = ScriptumTheme.FuenteTexto };

        private void Armar(IEnumerable<(Label Texto, Control? Accion)> renglones)
        {
            int Px(int v) => FilasAdaptables.Px(this, v);
            SuspendLayout();
            foreach (var viejo in Controls.Cast<Control>().Where(c => c != lblTitulo).ToList()) viejo.Dispose();
            lblTitulo.Location = new Point(Px(36), Px(20));
            int y = lblTitulo.Bottom + Px(12);
            foreach (var (texto, accion) in renglones)
            {
                Controls.Add(texto);
                texto.Location = new Point(Px(36), y);
                if (accion != null)
                {
                    Controls.Add(accion);
                    accion.Location = new Point(ClientSize.Width - Px(36) - accion.Width, y);
                }
                y = texto.Bottom + Px(10);
            }
            Height = y + Px(12);
            ResumeLayout();
        }
    }
}
