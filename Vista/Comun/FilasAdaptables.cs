using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Vista.Comun
{
    /// <summary>
    /// Barras de botones y filtros que bajan al renglón siguiente cuando la ventana es angosta, en vez de cortarse.
    /// Cada grupo (por ejemplo, un título con su campo) se mueve entero.
    /// </summary>
    internal static class FilasAdaptables
    {
        /// <summary>Ubica al abrir y cada vez que cambia el tamaño, ya con el tema y la escala aplicados.</summary>
        public static void Activar(Form formulario, Control panel, Action acomodar)
        {
            formulario.Load += (_, _) => acomodar();
            panel.Resize += (_, _) => { if (formulario.IsHandleCreated) acomodar(); };
        }

        /// <summary>Ubica los grupos de izquierda a derecha, apoyados sobre la misma base. Devuelve dónde termina el último renglón.</summary>
        public static int Ubicar(Control panel, int arriba, int separacion, params Control[][] grupos)
        {
            int margen = Px(panel, 12), derecha = panel.ClientSize.Width - margen;
            int x = margen, y = arriba, i = 0;
            separacion = Px(panel, separacion);
            var medidas = grupos.Select(Contorno).ToArray();
            while (i < grupos.Length)
            {
                int primero = i, ancho = 0;
                while (i < grupos.Length && (i == primero || x + ancho + separacion + medidas[i].Width <= derecha))
                {
                    ancho += (i == primero ? 0 : separacion) + medidas[i].Width;
                    i++;
                }

                int alto = medidas[primero..i].Max(m => m.Height), izquierda = x;
                for (int g = primero; g < i; g++)
                {
                    int dx = izquierda - medidas[g].Left, dy = y + alto - medidas[g].Bottom;
                    foreach (var c in grupos[g]) c.Location = new Point(c.Left + dx, c.Top + dy);
                    izquierda += medidas[g].Width + separacion;
                }
                y += alto + (i < grupos.Length ? Px(panel, 6) : 0);
            }
            return y;
        }

        /// <summary>Medida del diseñador (hecho a 120 ppp, 8 × 20 por letra) llevada a la escala de la pantalla.</summary>
        public static int Px(Control c, int valor) => (int)Math.Round(valor * c.DeviceDpi / 120.0);

        private static Rectangle Contorno(Control[] grupo) => grupo.Select(c => c.Bounds).Aggregate(Rectangle.Union);
    }
}
