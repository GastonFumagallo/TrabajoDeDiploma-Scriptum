using Controladora;
using Modelo;
using Servicios;
using System.ComponentModel;
using Vista.Comun;
using Vista.Inventario;
using Vista.Theme;

namespace Vista
{
    /// <summary>Pestaña "Facturas" del inventario: arriba las facturas de proveedores y abajo las entregas que cubre la elegida.</summary>
    [DesignerCategory("")]
    public sealed class PanelFacturasProveedor : UserControl
    {
        private sealed record OpcionFiltro(string Texto, FiltroFacturas Filtro)
        {
            public override string ToString() => Texto;
        }

        private readonly Panel panelAcciones = new() { Dock = DockStyle.Top, Height = 72 };
        private readonly Button btnNueva = Boton("Nueva factura", 160), btnAnular = Boton("Anular factura", 160);
        private readonly Label lblEstado = new() { Text = "Estado", AutoSize = true, Location = new Point(400, 6), Tag = "BLANCO" };
        private readonly ComboBox cbEstado = new() { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(400, 31), Width = 180 };
        private readonly Label lblProveedor = new() { Text = "Proveedor", AutoSize = true, Location = new Point(600, 6), Tag = "BLANCO" };
        private readonly ComboBox cbProveedor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(600, 31), Width = 260 };
        private readonly DataGridView dgvFacturas = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvEntregas = new() { Dock = DockStyle.Fill };
        private readonly Label lblDetalle = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Tag = "BLANCO" };
        private readonly CancellationTokenSource cts = new();
        private readonly bool puede = PermisoService.Instancia.TienePermiso(FacturaProveedorService.Permiso);
        private bool cargando = true, ocupado;

        /// <summary>Cuántas entregas faltan facturar, sin importar los filtros.</summary>
        public event Action<int>? SinFacturarContadas;
        /// <summary>Se registró o anuló una factura: cambió la cuenta del proveedor.</summary>
        public event Action? Cambiada;

        public PanelFacturasProveedor()
        {
            Dock = DockStyle.Fill;
            GrillaHelper.ConfigurarListado(dgvFacturas);
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.Numero), "Factura", peso: 140);
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.Proveedor), "Proveedor", peso: 210);
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.Fecha), "Fecha", peso: 80, formato: "dd/MM/yy");
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.Vencimiento), "Vence", peso: 80, formato: "dd/MM/yy");
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.Recibido), "Recibido", peso: 100, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.OtrosImportes), "Otros", peso: 90, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.Total), "Total", peso: 100, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.FaltaPagar), "Falta pagar", peso: 100, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.Diferencia), "Diferencia", peso: 95, formato: "+#,##0.00;-#,##0.00;0.00", derecha: true);
            GrillaHelper.Columna(dgvFacturas, nameof(FacturaProveedorDTO.Estado), "Estado", peso: 105);
            // Con la ventana chica se desplaza hacia el costado, en vez de cortar los importes.
            int[] minimos = [165, 170, 95, 95, 110, 90, 110, 110, 105, 130];
            for (int i = 0; i < minimos.Length; i++) dgvFacturas.Columns[i].MinimumWidth = minimos[i];

            GrillaHelper.ConfigurarListado(dgvEntregas);
            ColumnasEntrega(dgvEntregas);

            panelAcciones.Controls.AddRange([btnNueva, btnAnular, lblEstado, cbEstado, lblProveedor, cbProveedor]);
            var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
            cuerpo.Controls.Add(dgvFacturas, 0, 0);
            cuerpo.Controls.Add(lblDetalle, 0, 1);
            cuerpo.Controls.Add(dgvEntregas, 0, 2);
            Controls.Add(cuerpo);
            Controls.Add(panelAcciones);

            btnNueva.Visible = btnAnular.Visible = puede;
            cbEstado.Items.AddRange(
            [
                new OpcionFiltro("Vigentes", FiltroFacturas.Vigentes), new OpcionFiltro("Con diferencia", FiltroFacturas.ConDiferencia),
                new OpcionFiltro("Anuladas", FiltroFacturas.Anuladas), new OpcionFiltro("Todas", FiltroFacturas.Todas),
            ]);
            cbEstado.SelectedIndex = 0;
            cbEstado.SelectedIndexChanged += async (_, _) => await CargarAsync();
            cbProveedor.SelectedIndexChanged += async (_, _) => await CargarAsync();
            btnNueva.Click += async (_, _) => await NuevaAsync();
            btnAnular.Click += async (_, _) => await AnularAsync();
            dgvFacturas.SelectionChanged += (_, _) => MostrarElegida();
            dgvFacturas.CellFormatting += (_, e) =>
            {
                if (e.CellStyle == null || e.RowIndex < 0 || dgvFacturas.Rows[e.RowIndex].DataBoundItem is not FacturaProveedorDTO f) return;
                if (f.Anulada) e.CellStyle.ForeColor = Color.Gray;
                else if (f.Diferencia != 0) e.CellStyle.ForeColor = Color.Firebrick;
            };
            MostrarElegida();
        }

        /// <summary>Las columnas de una entrega, iguales acá y en el alta.</summary>
        internal static void ColumnasEntrega(DataGridView dgv)
        {
            GrillaHelper.Columna(dgv, nameof(EntregaDeProveedorDTO.Orden), "Orden", peso: 100);
            GrillaHelper.Columna(dgv, nameof(EntregaDeProveedorDTO.Fecha), "Entregada", peso: 100, formato: "dd/MM/yyyy");
            GrillaHelper.Columna(dgv, nameof(EntregaDeProveedorDTO.Remito), "Remito", peso: 160);
            GrillaHelper.Columna(dgv, nameof(EntregaDeProveedorDTO.Unidades), "Unidades", peso: 80, derecha: true);
            GrillaHelper.Columna(dgv, nameof(EntregaDeProveedorDTO.Importe), "Recibido a costo", peso: 120, formato: "N2", derecha: true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { cts.Cancel(); cts.Dispose(); }
            base.Dispose(disposing);
        }

        /// <summary>Acomoda botones y filtros en los renglones que hagan falta, como en las otras pestañas.</summary>
        public void AcomodarEn(Form formulario) => FilasAdaptables.Activar(formulario, panelAcciones, () =>
        {
            Control[][] botones = puede ? [[btnNueva], [btnAnular]] : [];
            panelAcciones.Height = FilasAdaptables.Px(this, 8) + FilasAdaptables.Ubicar(panelAcciones, FilasAdaptables.Px(this, 8), 6,
                [.. botones, [lblEstado, cbEstado], [lblProveedor, cbProveedor]]);
        });

        /// <summary>Carga el filtro de proveedores y, desde ahí, la lista.</summary>
        public Task IniciarAsync(IEnumerable<OpcionDTO> proveedores)
        {
            cbProveedor.DataSource = proveedores.ToList();
            cargando = false;
            return CargarAsync();
        }

        private FacturaProveedorDTO? Elegida =>
            dgvFacturas.SelectedRows.Count == 1 ? dgvFacturas.SelectedRows[0].DataBoundItem as FacturaProveedorDTO : null;

        public async Task CargarAsync(int? seleccionar = null)
        {
            if (cargando) return;
            seleccionar ??= Elegida?.FacturaId;
            try
            {
                var servicio = FacturaProveedorService.Instancia;
                int? proveedor = cbProveedor.SelectedItem is OpcionDTO { Id: > 0 } p ? p.Id : null;
                var facturas = await servicio.ObtenerAsync(((OpcionFiltro)cbEstado.SelectedItem!).Filtro, proveedor, cts.Token);
                int sinFacturar = await servicio.ContarSinFacturarAsync(cts.Token);
                if (IsDisposed) return;
                dgvFacturas.DataSource = facturas;
                if (seleccionar is int id) GrillaHelper.Seleccionar<FacturaProveedorDTO>(dgvFacturas, f => f.FacturaId == id);
                SinFacturarContadas?.Invoke(sinFacturar);
                MostrarElegida();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudieron cargar las facturas de proveedores.");
            }
        }

        private void MostrarElegida()
        {
            var f = Elegida;
            dgvEntregas.DataSource = f?.Entregas;
            lblDetalle.ForeColor = ScriptumTheme.Texto;
            lblDetalle.Text = f == null ? "No hay facturas para mostrar."
                : (f.Anulada ? $"Anulada el {f.FechaAnulacion:dd/MM/yyyy} · {f.UsuarioAnulacion}: {f.MotivoAnulacion}"
                    : $"Registrada el {f.FechaRegistro:dd/MM/yyyy} · {f.Usuario}") +
                  (f.Observaciones == null ? "" : $"  ·  Observaciones: {f.Observaciones}");
            btnAnular.Enabled = !ocupado && f is { Anulada: false };
            btnNueva.Enabled = !ocupado;
        }

        private async Task NuevaAsync()
        {
            int id;
            using (var frm = new FrmNuevaFacturaProveedor(cbProveedor.SelectedItem is OpcionDTO { Id: > 0 } p ? p.Id : null))
            {
                if (frm.ShowDialog(this) != DialogResult.OK) return;
                id = frm.FacturaId;
            }
            await CargarAsync(id);
            Cambiada?.Invoke();
        }

        private async Task AnularAsync()
        {
            if (ocupado || Elegida is not { } f) return;
            if (DlgTexto.Pedir(this, $"Anular {f.Numero}", "Sus entregas quedan sin facturar. Motivo (obligatorio):") is not string motivo) return;
            ocupado = UseWaitCursor = true;
            MostrarElegida();
            try
            {
                var r = await FacturaProveedorService.Instancia.AnularAsync(f.FacturaId, motivo, cts.Token);
                MessageBox.Show(this, r.Mensaje, "Anular factura", MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                await CargarAsync();
                if (r.Exito) Cambiada?.Invoke();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo anular la factura.");
            }
            finally
            {
                ocupado = UseWaitCursor = false;
                if (!IsDisposed) MostrarElegida();
            }
        }

        private static Button Boton(string texto, int ancho) => new() { Text = texto, Size = new Size(ancho, 56), Location = new Point(0, 8) };
    }
}
