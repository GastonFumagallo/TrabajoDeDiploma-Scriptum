using Controladora;
using Modelo;
using Servicios;
using System.ComponentModel;
using Vista.Comun;
using Vista.Inventario;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Pestaña "Devoluciones a proveedores" del inventario: arriba las devoluciones y abajo los libros de la elegida.
    /// Avisa con <see cref="StockCambiado"/> cuando algo entró o salió, para que el inventario se vuelva a leer.
    /// </summary>
    [DesignerCategory("")]
    public sealed class PanelDevolucionesProveedor : UserControl
    {
        private sealed record OpcionEstado(string Texto, string? Codigo)
        {
            public override string ToString() => Texto;
        }

        private readonly Panel panelAcciones = new() { Dock = DockStyle.Top, Height = 72 };
        private readonly Button btnNueva = Boton("Nueva devolución", 170), btnRespuesta = Boton("Cargar respuesta", 160),
            btnPdf = Boton("Guardar PDF", 130), btnAnular = Boton("Anular devolución", 170);
        private readonly Label lblEstado = new() { Text = "Estado", AutoSize = true, Location = new Point(700, 6), Tag = "BLANCO" };
        private readonly ComboBox cbEstado = new() { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(700, 31), Width = 180 };
        private readonly Label lblProveedor = new() { Text = "Proveedor", AutoSize = true, Location = new Point(900, 6), Tag = "BLANCO" };
        private readonly ComboBox cbProveedor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(900, 31), Width = 260 };
        private readonly DataGridView dgvDevoluciones = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvLineas = new() { Dock = DockStyle.Fill };
        private readonly Label lblResultado = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Tag = "BLANCO" };
        private readonly CancellationTokenSource cts = new();
        private readonly bool puede = PermisoService.Instancia.TienePermiso(DevolucionProveedorService.Permiso);
        private bool cargando = true, ocupado;

        public event Action? StockCambiado;
        /// <summary>Cuántas esperan respuesta, sin importar los filtros.</summary>
        public event Action<int>? PendientesContadas;

        public PanelDevolucionesProveedor()
        {
            Dock = DockStyle.Fill;
            GrillaHelper.ConfigurarListado(dgvDevoluciones);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.Numero), "N° devolución", peso: 105);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.Fecha), "Fecha", peso: 90, formato: "dd/MM/yy");
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.Proveedor), "Proveedor", peso: 200);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.Motivo), "Motivo", peso: 90);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.Unidades), "Unidades", peso: 80, derecha: true);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.Total), "A costo", peso: 100, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.Estado), "Estado", peso: 95);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.ImporteAcreditado), "Acreditado", peso: 100, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvDevoluciones, nameof(DevolucionProveedorDTO.Usuario), "Registró", peso: 100);

            GrillaHelper.ConfigurarListado(dgvLineas);
            GrillaHelper.Columna(dgvLineas, nameof(LineaDevolucionProveedorDTO.Titulo), "Libro", peso: 240);
            GrillaHelper.Columna(dgvLineas, nameof(LineaDevolucionProveedorDTO.Entrega), "Entrega", peso: 200);
            GrillaHelper.Columna(dgvLineas, nameof(LineaDevolucionProveedorDTO.Cantidad), "Cantidad", peso: 70, derecha: true);
            GrillaHelper.Columna(dgvLineas, nameof(LineaDevolucionProveedorDTO.Costo), "Costo unit.", peso: 90, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvLineas, nameof(LineaDevolucionProveedorDTO.Subtotal), "Subtotal", peso: 90, formato: "N2", derecha: true);

            panelAcciones.Controls.AddRange([btnNueva, btnRespuesta, btnPdf, btnAnular, lblEstado, cbEstado, lblProveedor, cbProveedor]);
            var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
            cuerpo.Controls.Add(dgvDevoluciones, 0, 0);
            cuerpo.Controls.Add(lblResultado, 0, 1);
            cuerpo.Controls.Add(dgvLineas, 0, 2);
            Controls.Add(cuerpo);
            Controls.Add(panelAcciones);

            btnNueva.Visible = btnRespuesta.Visible = btnAnular.Visible = puede;
            cbEstado.Items.AddRange(
            [
                new OpcionEstado("Todas", null), new OpcionEstado("Pendientes", EstadoDevolucionProveedor.Pendiente),
                new OpcionEstado("Repuestas", EstadoDevolucionProveedor.Repuesta), new OpcionEstado("Acreditadas", EstadoDevolucionProveedor.Acreditada),
                new OpcionEstado("Rechazadas", EstadoDevolucionProveedor.Rechazada), new OpcionEstado("Anuladas", EstadoDevolucionProveedor.Anulada),
            ]);
            cbEstado.SelectedIndex = 0;
            cbEstado.SelectedIndexChanged += async (_, _) => await CargarAsync();
            cbProveedor.SelectedIndexChanged += async (_, _) => await CargarAsync();
            btnNueva.Click += async (_, _) => await NuevaAsync();
            btnRespuesta.Click += async (_, _) => await CargarRespuestaAsync();
            btnAnular.Click += async (_, _) => await AnularAsync();
            btnPdf.Click += async (_, _) =>
            {
                if (Elegida is { } d) await EjecutarAsync(() => GuardarPdfAsync(this, d.DevolucionId, cts.Token), "No se pudo guardar el PDF.");
            };
            dgvDevoluciones.SelectionChanged += (_, _) => MostrarElegida();
            dgvDevoluciones.CellFormatting += (_, e) =>
            {
                if (e.CellStyle == null || e.RowIndex < 0 || dgvDevoluciones.Rows[e.RowIndex].DataBoundItem is not DevolucionProveedorDTO d) return;
                e.CellStyle.ForeColor = d.EstadoCodigo switch
                {
                    EstadoDevolucionProveedor.Pendiente => Color.DarkBlue,
                    EstadoDevolucionProveedor.Anulada => Color.Gray,
                    EstadoDevolucionProveedor.Rechazada => Color.Firebrick,
                    _ => Color.DarkGreen,
                };
            };
            MostrarElegida();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { cts.Cancel(); cts.Dispose(); }
            base.Dispose(disposing);
        }

        /// <summary>Acomoda botones y filtros en los renglones que hagan falta, como en las otras pestañas.</summary>
        public void AcomodarEn(Form formulario) => FilasAdaptables.Activar(formulario, panelAcciones, () =>
        {
            Control[][] botones = puede ? [[btnNueva], [btnRespuesta], [btnPdf], [btnAnular]] : [[btnPdf]];
            panelAcciones.Height = FilasAdaptables.Px(this, 8) + FilasAdaptables.Ubicar(panelAcciones, FilasAdaptables.Px(this, 8), 6,
                [.. botones, [lblEstado, cbEstado], [lblProveedor, cbProveedor]]);
        });

        /// <summary>Muestra sólo las que esperan respuesta del proveedor.</summary>
        public void FiltrarPendientes() => cbEstado.SelectedItem = cbEstado.Items.Cast<OpcionEstado>().First(o => o.Codigo == EstadoDevolucionProveedor.Pendiente);

        /// <summary>Carga el filtro de proveedores y, desde ahí, la lista.</summary>
        public Task IniciarAsync(IEnumerable<OpcionDTO> proveedores)
        {
            cbProveedor.DataSource = proveedores.ToList();
            cargando = false;
            return CargarAsync();
        }

        private DevolucionProveedorDTO? Elegida =>
            dgvDevoluciones.SelectedRows.Count == 1 ? dgvDevoluciones.SelectedRows[0].DataBoundItem as DevolucionProveedorDTO : null;

        public async Task CargarAsync(int? seleccionar = null)
        {
            if (cargando) return;
            seleccionar ??= Elegida?.DevolucionId;
            try
            {
                var servicio = DevolucionProveedorService.Instancia;
                string? estado = ((OpcionEstado)cbEstado.SelectedItem!).Codigo;
                int? proveedor = cbProveedor.SelectedItem is OpcionDTO { Id: > 0 } p ? p.Id : null;
                var devoluciones = await servicio.ObtenerAsync(estado, proveedor, cts.Token);
                int pendientes = await servicio.ContarPendientesAsync(cts.Token);
                if (IsDisposed) return;
                dgvDevoluciones.DataSource = devoluciones;
                if (seleccionar is int id) GrillaHelper.Seleccionar<DevolucionProveedorDTO>(dgvDevoluciones, d => d.DevolucionId == id);
                PendientesContadas?.Invoke(pendientes);
                MostrarElegida();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudieron cargar las devoluciones a proveedores.");
            }
        }

        private void MostrarElegida()
        {
            var d = Elegida;
            dgvLineas.DataSource = d?.Lineas;
            lblResultado.ForeColor = ScriptumTheme.Texto;
            lblResultado.Text = d == null ? "No hay devoluciones para mostrar."
                : (d.EstadoCodigo == EstadoDevolucionProveedor.Pendiente ? "Falta la respuesta del proveedor." : d.Resultado) +
                  (d.Observaciones == null ? "" : $"  ·  Observaciones: {d.Observaciones}");
            btnRespuesta.Enabled = btnAnular.Enabled = !ocupado && d?.EstadoCodigo == EstadoDevolucionProveedor.Pendiente;
            btnPdf.Enabled = !ocupado && d != null;
            btnNueva.Enabled = !ocupado;
        }

        private async Task NuevaAsync()
        {
            int id;
            using (var frm = new FrmNuevaDevolucionProveedor(cbProveedor.SelectedItem is OpcionDTO { Id: > 0 } p ? p.Id : null))
            {
                if (frm.ShowDialog(this) != DialogResult.OK) return;
                id = frm.DevolucionId;
            }
            await CargarAsync(id);
            StockCambiado?.Invoke();
        }

        private async Task CargarRespuestaAsync()
        {
            if (Elegida is not { } d) return;
            using var dlg = new DlgRespuestaDevolucion(d);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var servicio = DevolucionProveedorService.Instancia;
            await CerrarAsync(d, "Respuesta del proveedor", () => dlg.Respuesta switch
            {
                EstadoDevolucionProveedor.Repuesta => servicio.ReponerAsync(d.DevolucionId, cts.Token),
                EstadoDevolucionProveedor.Acreditada => servicio.AcreditarAsync(d.DevolucionId, dlg.NotaCredito, dlg.Importe, cts.Token),
                _ => servicio.RechazarAsync(d.DevolucionId, dlg.MotivoRechazo, dlg.VuelvenAlStock, cts.Token),
            });
        }

        private async Task AnularAsync()
        {
            if (Elegida is not { } d) return;
            if (DlgTexto.Pedir(this, $"Anular {d.Numero}", $"Vuelven {d.Unidades} unidad(es) al stock. Motivo (obligatorio):") is not string motivo) return;
            await CerrarAsync(d, "Anular devolución", () => DevolucionProveedorService.Instancia.AnularAsync(d.DevolucionId, motivo, cts.Token));
        }

        private async Task CerrarAsync(DevolucionProveedorDTO d, string titulo, Func<Task<ResultadoOperacion>> accion)
        {
            await EjecutarAsync(async () =>
            {
                var r = await accion();
                MessageBox.Show(this, r.Mensaje, titulo, MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                await CargarAsync(d.DevolucionId);
                if (r.Exito) StockCambiado?.Invoke();
            }, "No se pudo guardar. No se modificó el stock.");
        }

        /// <summary>Pregunta dónde y guarda el comprobante. También lo usa la ventana de alta.</summary>
        internal static async Task GuardarPdfAsync(IWin32Window owner, int devolucionId, CancellationToken ct)
        {
            using var dialogo = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = $"{DevolucionProveedor.FormatearNumero(devolucionId)}.pdf" };
            if (dialogo.ShowDialog(owner) != DialogResult.OK) return;
            string? error = null;
            if (await DevolucionProveedorService.Instancia.GenerarPdfAsync(devolucionId, ct) is not var (_, contenido)) error = "La devolución ya no existe.";
            else
                try
                {
                    await File.WriteAllBytesAsync(dialogo.FileName, contenido, ct);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    error = $"No se pudo escribir {dialogo.FileName}.\n\nSi está abierto en otro programa, ciérrelo; si no, elija otra carpeta.";
                }
            MessageBox.Show(owner, error ?? $"Se guardó {dialogo.FileName}.", "Guardar PDF", MessageBoxButtons.OK, error == null ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private async Task EjecutarAsync(Func<Task> accion, string mensajeError)
        {
            if (ocupado) return;
            ocupado = UseWaitCursor = true;
            MostrarElegida();
            try
            {
                await accion();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, mensajeError);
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
