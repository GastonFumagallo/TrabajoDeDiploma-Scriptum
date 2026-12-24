using Controladora;
using Modelo;
using Modelo.Seguridad;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using Vista.Comun;

namespace Vista
{
    public partial class FrmHome : Form
    {
        private readonly PanelAvisos avisos = new();
        private readonly CancellationTokenSource cts = new();

        public FrmHome()
        {
            InitializeComponent();
            SetWelcomeText($"Bienvenido, {GetNombreUsuarioParaSaludo()}");
            var hoy = DateTime.Today.ToString("dddd d 'de' MMMM 'de' yyyy");
            lblFecha.Text = char.ToUpper(hoy[0]) + hoy[1..];
            avisos.Elegido += destino => (TopLevelControl as FrmMenu)?.Navegar<FrmGestionarInventario>(f => f.IrA(destino));
            Controls.Add(avisos);
            AutoScroll = true;   // en una ventana baja, las dos tarjetas no entran
            Resize += (_, _) => Centrar();
            FormClosing += (_, _) => cts.Cancel();
            Disposed += (_, _) => cts.Dispose();
            Load += async (_, _) => await CargarAvisosAsync();
            Centrar();
        }

        private async Task CargarAvisosAsync()
        {
            var token = cts.Token;
            try
            {
                var pendientes = await AvisosInicioService.Instancia.ObtenerPendientesAsync(token);
                if (IsDisposed) return;
                avisos.Mostrar(pendientes.Avisos());
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, token)) { return; }
            catch (Exception ex)
            {
                ManejadorErrores.Registrar(ex);
                if (IsDisposed) return;
                avisos.MostrarError();
            }
            Centrar();
        }

        public string GetNombreUsuarioParaSaludo()
        {
            try
            {
                var usuario = Sesion.Instancia.Usuario;
                if (usuario != null)
                {
                    var persona = usuario.USU_Persona;
                    if (persona != null)
                    {
                        var nom = string.IsNullOrWhiteSpace(persona.PER_Nombre) ? usuario.USU_Nombre : persona.PER_Nombre;
                        return (nom).Trim();
                    }

                    return usuario.USU_Nombre ?? "Usuario";
                }

                return "Usuario";
            }
            catch
            {
                return "Usuario";
            }
        }

        /// <summary>Centra la bienvenida y, si hay, los avisos debajo, sea cual sea el tamaño de la ventana.</summary>
        private void Centrar()
        {
            avisos.Width = Math.Min(panelBienvenida.Width, ClientSize.Width);   // en una ventana angosta, "Ver" tiene que seguir a la vista
            int separacion = FilasAdaptables.Px(this, 16);
            int alto = panelBienvenida.Height + (avisos.Visible ? separacion + avisos.Height : 0);
            int x = Math.Max(0, (ClientSize.Width - panelBienvenida.Width) / 2) + AutoScrollPosition.X;
            int y = Math.Max(0, (ClientSize.Height - alto) / 2 - 30) + AutoScrollPosition.Y;
            panelBienvenida.Location = new Point(x, y);
            avisos.Location = new Point(x, panelBienvenida.Bottom + separacion);
        }

        // lblInicio es una etiqueta de alto fijo dentro de la tarjeta (AutoSize = false, TextAlign = BottomLeft):
        // los saludos largos se parten en dos líneas sin mover el resto de la tarjeta.
        public void SetWelcomeText(string text) => lblInicio.Text = text;
    }

}