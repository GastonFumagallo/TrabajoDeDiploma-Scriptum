using Controladora;
using Modelo;
using Servicios;
using System.ComponentModel;
using Vista.Comun;
using Vista.Inventario;
using Vista.Theme;

namespace Vista
{
    /// <summary>Pestaña "Cuentas" del inventario: arriba lo que se le debe a cada proveedor y abajo los movimientos del elegido.</summary>
    [DesignerCategory("")]
    public sealed class PanelCuentasProveedor : UserControl
    {
        private readonly Panel panelAcciones = new() { Dock = DockStyle.Top, Height = 72 };
        private readonly Button btnPagar = Boton("Registrar pago", 160), btnNota = Boton("Nota de crédito", 160), btnAnular = Boton("Anular movimiento", 180);
        private readonly Label lblVer = new() { Text = "Proveedores", AutoSize = true, Location = new Point(520, 6), Tag = "BLANCO" };
        private readonly ComboBox cbVer = new() { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(520, 31), Width = 220 };
        private readonly DataGridView dgvCuentas = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvMovimientos = new() { Dock = DockStyle.Fill };
        private readonly Label lblDetalle = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Tag = "BLANCO" };
        private readonly CancellationTokenSource cts = new();
        private readonly bool puede = PermisoService.Instancia.TienePermiso(CuentaProveedorService.Permiso);
        private bool cargando = true, ocupado;

        /// <summary>Se registró o anuló algo: cambió lo que falta pagar de las facturas.</summary>
        public event Action? Cambiada;

        public PanelCuentasProveedor()
        {
            Dock = DockStyle.Fill;
            GrillaHelper.ConfigurarListado(dgvCuentas);
            GrillaHelper.Columna(dgvCuentas, nameof(CuentaProveedorDTO.Proveedor), "Proveedor", peso: 260).MinimumWidth = 200;
            GrillaHelper.Columna(dgvCuentas, nameof(CuentaProveedorDTO.Saldo), "Saldo", peso: 110, formato: "N2", derecha: true).MinimumWidth = 130;
            GrillaHelper.Columna(dgvCuentas, nameof(CuentaProveedorDTO.Vencido), "Vencido", peso: 110, formato: "N2", derecha: true).MinimumWidth = 130;
            GrillaHelper.Columna(dgvCuentas, nameof(CuentaProveedorDTO.ProximoVencimiento), "Próx. vencimiento", peso: 120, formato: "dd/MM/yyyy").MinimumWidth = 185;

            GrillaHelper.ConfigurarListado(dgvMovimientos);
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCuentaProveedorDTO.Fecha), "Fecha", peso: 80, formato: "dd/MM/yyyy").MinimumWidth = 115;
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCuentaProveedorDTO.Descripcion), "Movimiento", peso: 220);
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCuentaProveedorDTO.Debe), "Debe", peso: 100, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCuentaProveedorDTO.Haber), "Haber", peso: 100, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCuentaProveedorDTO.Saldo), "Saldo", peso: 100, formato: "N2", derecha: true);

            panelAcciones.Controls.AddRange([btnPagar, btnNota, btnAnular, lblVer, cbVer]);
            var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            cuerpo.Controls.Add(dgvCuentas, 0, 0);
            cuerpo.Controls.Add(dgvMovimientos, 0, 1);
            cuerpo.Controls.Add(lblDetalle, 0, 2);
            Controls.Add(cuerpo);
            Controls.Add(panelAcciones);

            btnPagar.Visible = btnNota.Visible = btnAnular.Visible = puede;
            cbVer.Items.AddRange(["Con algo pendiente", "Todos"]);
            cbVer.SelectedIndex = 0;
            cbVer.SelectedIndexChanged += async (_, _) => await CargarAsync();
            btnPagar.Click += async (_, _) => await PagarAsync();
            btnNota.Click += async (_, _) => await CargarNotaAsync();
            btnAnular.Click += async (_, _) => await AnularAsync();
            dgvCuentas.SelectionChanged += async (_, _) => { if (!cargando) await CargarMovimientosAsync(); };
            dgvMovimientos.SelectionChanged += (_, _) => Actualizar();
            dgvCuentas.CellFormatting += (_, e) =>
            {
                if (e.CellStyle != null && e.RowIndex >= 0 && dgvCuentas.Rows[e.RowIndex].DataBoundItem is CuentaProveedorDTO { Vencido: > 0 })
                    e.CellStyle.ForeColor = Color.Firebrick;
            };
            dgvMovimientos.CellFormatting += (_, e) =>
            {
                if (e.CellStyle != null && e.RowIndex >= 0 && dgvMovimientos.Rows[e.RowIndex].DataBoundItem is MovimientoCuentaProveedorDTO { Anulado: true })
                    e.CellStyle.ForeColor = Color.Gray;
            };
            Actualizar();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { cts.Cancel(); cts.Dispose(); }
            base.Dispose(disposing);
        }

        /// <summary>Acomoda botones y filtros en los renglones que hagan falta, como en las otras pestañas.</summary>
        public void AcomodarEn(Form formulario) => FilasAdaptables.Activar(formulario, panelAcciones, () =>
        {
            Control[][] botones = puede ? [[btnPagar], [btnNota], [btnAnular]] : [];
            panelAcciones.Height = FilasAdaptables.Px(this, 8) + FilasAdaptables.Ubicar(panelAcciones, FilasAdaptables.Px(this, 8), 6, [.. botones, [lblVer, cbVer]]);
        });

        public Task IniciarAsync()
        {
            cargando = false;
            return CargarAsync();
        }

        private CuentaProveedorDTO? Elegida =>
            dgvCuentas.SelectedRows.Count == 1 ? dgvCuentas.SelectedRows[0].DataBoundItem as CuentaProveedorDTO : null;

        private MovimientoCuentaProveedorDTO? Movimiento =>
            dgvMovimientos.SelectedRows.Count == 1 ? dgvMovimientos.SelectedRows[0].DataBoundItem as MovimientoCuentaProveedorDTO : null;

        public async Task CargarAsync()
        {
            if (cargando) return;
            int? elegido = Elegida?.ProveedorId;
            try
            {
                var cuentas = await CuentaProveedorService.Instancia.ObtenerCuentasAsync(soloPendientes: cbVer.SelectedIndex == 0, cts.Token);
                if (IsDisposed) return;
                cargando = true;   // enlazar la lista cambia la selección: los movimientos se leen una sola vez, al final
                try
                {
                    dgvCuentas.DataSource = cuentas;
                    if (elegido is int id) GrillaHelper.Seleccionar<CuentaProveedorDTO>(dgvCuentas, c => c.ProveedorId == id);
                }
                finally { cargando = false; }
                await CargarMovimientosAsync();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudieron cargar las cuentas de proveedores.");
            }
        }

        private async Task CargarMovimientosAsync()
        {
            var cuenta = Elegida;
            try
            {
                var movimientos = cuenta == null ? [] : await CuentaProveedorService.Instancia.ObtenerMovimientosAsync(cuenta.ProveedorId, cts.Token);
                if (IsDisposed || cuenta?.ProveedorId != Elegida?.ProveedorId) return;   // mientras se leía se eligió otro
                dgvMovimientos.DataSource = movimientos;
                Actualizar();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudieron cargar los movimientos del proveedor.");
            }
        }

        private void Actualizar()
        {
            var m = Movimiento;
            lblDetalle.ForeColor = ScriptumTheme.Texto;
            lblDetalle.Text = Elegida == null
                ? cbVer.SelectedIndex == 0 ? "No hay facturas sin pagar ni notas de crédito sin usar." : "Todavía no se cargó ninguna factura."
                : m == null ? "" : $"{m.Descripcion}: {m.Detalle}";
            btnPagar.Enabled = btnNota.Enabled = !ocupado && Elegida != null;
            // Una factura se anula desde su pestaña, donde están las entregas que cubre.
            btnAnular.Enabled = !ocupado && m is { Anulado: false, Tipo: not TipoMovimientoCuentaProveedor.Factura };
        }

        private async Task PagarAsync()
        {
            if (ocupado || Elegida is not { } cuenta) return;
            using (var frm = new FrmPagoProveedor(cuenta.ProveedorId, cuenta.Proveedor))
                if (frm.ShowDialog(this) != DialogResult.OK) return;
            await CargarAsync();
            Cambiada?.Invoke();
        }

        private async Task CargarNotaAsync()
        {
            if (ocupado || Elegida is not { } cuenta) return;
            using var dlg = new DlgNotaCredito(cuenta.Proveedor);
            // Si se rechaza, se vuelve a abrir con lo que ya estaba escrito.
            while (dlg.ShowDialog(this) == DialogResult.OK)
                if (await EjecutarAsync("Nota de crédito", () => CuentaProveedorService.Instancia.RegistrarNotaCreditoAsync(new NotaCreditoSolicitud
                {
                    ProveedorId = cuenta.ProveedorId, Numero = dlg.Numero, Fecha = dlg.Fecha, Importe = dlg.Importe, Motivo = dlg.Motivo,
                }, cts.Token), "No se pudo registrar la nota de crédito.")) return;
        }

        private async Task AnularAsync()
        {
            if (ocupado || Movimiento is not { Anulado: false } m) return;
            bool pago = m.Tipo == TipoMovimientoCuentaProveedor.Pago;
            if (!pago && m.Tipo != TipoMovimientoCuentaProveedor.NotaCredito) return;
            string consigna = pago ? "Lo que cubría vuelve a quedar sin pagar. Motivo (obligatorio):" : "Deja de descontarse de la deuda. Motivo (obligatorio):";
            if (DlgTexto.Pedir(this, $"Anular {m.Descripcion}", consigna) is not string motivo) return;
            var servicio = CuentaProveedorService.Instancia;
            await EjecutarAsync("Anular movimiento", () => pago ? servicio.AnularPagoAsync(m.Id, motivo, cts.Token) : servicio.AnularNotaAsync(m.Id, motivo, cts.Token),
                "No se pudo anular el movimiento.");
        }

        /// <summary>Hace el cambio, informa el resultado y recarga. Devuelve si se hizo.</summary>
        private async Task<bool> EjecutarAsync(string titulo, Func<Task<ResultadoOperacion>> accion, string mensajeError)
        {
            ocupado = UseWaitCursor = true;
            Actualizar();
            try
            {
                var r = await accion();
                MessageBox.Show(this, r.Mensaje, titulo, MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                await CargarAsync();
                if (r.Exito) Cambiada?.Invoke();
                return r.Exito;
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { return true; }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, mensajeError);
                return false;
            }
            finally
            {
                ocupado = UseWaitCursor = false;
                if (!IsDisposed) Actualizar();
            }
        }

        private static Button Boton(string texto, int ancho) => new() { Text = texto, Size = new Size(ancho, 56), Location = new Point(0, 8) };
    }
}
