using Controladora;
using Modelo;
using Modelo.Seguridad;
using Servicios;
using Vista.Comun;

namespace Vista
{
    /// <summary>
    /// Libros de una venta y sus devoluciones. Las devoluciones se reimprimen y, mientras su caja siga abierta, se
    /// anulan desde acá. Las anuladas siguen a la vista, tachadas.
    /// </summary>
    public partial class FrmDetalles : Form
    {
        private readonly DevolucionesService servicio = DevolucionesService.Instancia;
        private readonly BindingSource bsDetalles = new(), bsDevoluciones = new();
        private readonly VentaDTO venta;
        private readonly Font fuenteAnulada;
        private bool ocupado;
        private bool cerrarAlTerminar;   // pidieron cerrar (el usuario o la expiración de sesión) mientras se guardaba

        /// <summary>Se anuló alguna devolución: el listado de ventas quedó desactualizado.</summary>
        public bool HuboCambios { get; private set; }

        public FrmDetalles(VentaDTO venta)
        {
            InitializeComponent();
            this.venta = venta;
            Text = $"Detalle de {venta.Comprobante} — {venta.Cliente} — {venta.Estado}";
            fuenteAnulada = new Font(dgvDevoluciones.Font, FontStyle.Strikeout);
            Disposed += (_, _) => fuenteAnulada.Dispose();

            GrillaHelper.ConfigurarListado(dgvDetalles);
            GrillaHelper.Columna(dgvDetalles, nameof(DetalleVentaDTO.Libro), "Libro", peso: 260);
            GrillaHelper.Columna(dgvDetalles, nameof(DetalleVentaDTO.Cantidad), "Cantidad", peso: 70, derecha: true);
            GrillaHelper.Columna(dgvDetalles, nameof(DetalleVentaDTO.Devueltos), "Devueltos", peso: 75, derecha: true);
            GrillaHelper.Columna(dgvDetalles, nameof(DetalleVentaDTO.PrecioUnitario), "Precio unitario", peso: 100, formato: "C2", derecha: true);
            GrillaHelper.Columna(dgvDetalles, nameof(DetalleVentaDTO.Subtotal), "Subtotal", peso: 100, formato: "C2", derecha: true);
            dgvDetalles.DataSource = bsDetalles;

            GrillaHelper.ConfigurarListado(dgvDevoluciones);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionListadoDTO.Comprobante), "Comprobante", peso: 130);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionListadoDTO.Fecha), "Fecha", peso: 155, formato: "dd/MM/yyyy HH:mm");
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionListadoDTO.Libros), "Libros", peso: 170);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionListadoDTO.Danados), "Dañados", peso: 88, derecha: true);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionListadoDTO.Total), "Devuelto", peso: 100, formato: "C2", derecha: true);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionListadoDTO.Usuario), "Usuario", peso: 105);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionListadoDTO.Motivo), "Motivo", peso: 120);
            dgvDevoluciones.DataSource = bsDevoluciones;

            dgvDevoluciones.CellFormatting += (_, e) =>
            {
                if (e.CellStyle == null || Fila(e.RowIndex) is not { Anulada: true }) return;
                e.CellStyle.Font = fuenteAnulada;
                e.CellStyle.ForeColor = Color.Gray;
            };
            dgvDevoluciones.CellToolTipTextNeeded += (_, e) =>
            {
                if (Fila(e.RowIndex) is { } d)
                    e.ToolTipText = d.Anulada ? $"Anulada: {d.MotivoAnulacion}" : $"{d.Libros}\nMotivo: {d.Motivo}";
            };
            // SelectionChanged puede llegar antes de que cambie la fila actual: con los dos, los botones no quedan atrasados.
            dgvDevoluciones.SelectionChanged += (_, _) => ActualizarAcciones();
            dgvDevoluciones.CurrentCellChanged += (_, _) => ActualizarAcciones();

            btnVerComprobante.Visible = PermisoService.Instancia.TienePermiso("VerTickets");
            btnAnularDevolucion.Visible = PermisoService.Instancia.TienePermiso(DevolucionesService.Permiso);
            btnVerComprobante.Click += async (_, _) => await VerComprobanteAsync();
            btnAnularDevolucion.Click += async (_, _) => await AnularAsync();
            FormClosing += (_, e) =>
            {
                if (!ocupado) return;
                e.Cancel = true;
                cerrarAlTerminar = true;
            };
            Load += async (_, _) => await CargarAsync();
        }

        private DevolucionListadoDTO? Fila(int indice) =>
            indice >= 0 && indice < dgvDevoluciones.Rows.Count ? dgvDevoluciones.Rows[indice].DataBoundItem as DevolucionListadoDTO : null;

        private DevolucionListadoDTO? Seleccionada => dgvDevoluciones.CurrentRow?.DataBoundItem as DevolucionListadoDTO;

        /// <summary>La pantalla se cerró mientras había un diálogo encima (por ejemplo, porque expiró la sesión).</summary>
        private bool Cerrandose => IsDisposed || DialogResult != DialogResult.None || Sesion.Instancia.Usuario == null;

        private async Task CargarAsync()
        {
            try
            {
                UseWaitCursor = true;
                var devoluciones = await servicio.ListarAsync(venta.VENDTO_ID);
                if (Cerrandose) return;
                bsDetalles.DataSource = ControladoraDetallesVenta.Instancia.BuscarDetalles(venta.VENDTO_ID);
                bsDevoluciones.DataSource = devoluciones.ToList();
                lblDevoluciones.Text = devoluciones.Count == 0 ? "Esta venta no tiene devoluciones." : "Devoluciones";
                ActualizarAcciones();
            }
            catch (Exception) when (Cerrandose) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo cargar el detalle de la venta.");
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private void ActualizarAcciones()
        {
            btnVerComprobante.Enabled = !ocupado && Seleccionada != null;
            btnAnularDevolucion.Enabled = !ocupado && Seleccionada is { PuedeAnularse: true };
        }

        private async Task VerComprobanteAsync()
        {
            if (ocupado || Seleccionada is not { } devolucion) return;
            await MostrarComprobanteAsync(this, devolucion.Id);
        }

        /// <summary>Muestra el comprobante de una devolución, desde donde se imprime.</summary>
        internal static async Task MostrarComprobanteAsync(Form owner, int devolucionId)
        {
            try
            {
                var ticket = await DevolucionesService.Instancia.GenerarTicketAsync(devolucionId);
                if (ticket == null || owner.IsDisposed) return;
                using var frmTicket = new FrmTickets(ticket);
                frmTicket.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                if (!owner.IsDisposed) ManejadorErrores.Mostrar(owner, ex, "No se pudo generar el comprobante de la devolución.");
            }
        }

        private async Task AnularAsync()
        {
            if (ocupado || Seleccionada is not { PuedeAnularse: true } devolucion) return;
            if (DialogoMotivo.Pedir(this, $"Anular devolución {devolucion.Comprobante}") is not string motivo) return;
            int sanos = devolucion.Unidades - devolucion.Danados;
            if (MessageBox.Show(this,
                    $"¿Anular la devolución {devolucion.Comprobante}?\n\n{devolucion.Libros}\n{devolucion.Total:C2}\n\n" +
                    (sanos > 0 ? $"• Se descuentan del stock los libros que habían vuelto: {sanos}.\n" : "") +
                    "• Deja de contar en la caja y en los reportes: el dinero no tiene que haber salido.\n" +
                    "• Sigue a la vista con el motivo. No se puede deshacer.",
                    "Anular devolución", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            if (Cerrandose) return;

            Bloquear(true);
            cerrarAlTerminar = false;
            try
            {
                await servicio.AnularAsync(devolucion.Id, motivo);
                HuboCambios = true;
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo anular la devolución.");
            }
            finally
            {
                Bloquear(false);
            }
            if (cerrarAlTerminar) Close();
            else await CargarAsync();
        }

        private void Bloquear(bool valor)
        {
            ocupado = valor;
            dgvDevoluciones.Enabled = btnCerrar.Enabled = !valor;
            ActualizarAcciones();
        }
    }
}
