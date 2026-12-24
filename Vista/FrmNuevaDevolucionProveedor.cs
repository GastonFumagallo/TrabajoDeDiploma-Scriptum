using Controladora;
using Modelo;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Alta de una devolución a proveedor: se elige cuánto devolver de cada libro que entregó. Cierra con OK si se registró,
    /// y deja su número en <see cref="DevolucionId"/>.
    /// </summary>
    public sealed class FrmNuevaDevolucionProveedor : Form
    {
        private sealed class Fila(RecibidoParaDevolverDTO r)
        {
            public RecibidoParaDevolverDTO Recibido { get; } = r;
            public string Titulo => Recibido.Titulo;
            public string Entrega => Recibido.Entrega;
            public int Recibidas => Recibido.Recibidas;
            public int YaDevueltas => Recibido.YaDevueltas;
            public int Stock => Recibido.Stock;
            public decimal Costo => Recibido.Costo;
            public int Devolver { get; set; }
        }

        private sealed record OpcionMotivo(string Codigo)
        {
            public override string ToString() => MotivoDevolucionProveedor.Descripcion(Codigo);
        }

        private const string Titulo = "Nueva devolución a proveedor";
        private readonly ComboBox cbProveedor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380, Margin = new Padding(3, 6, 3, 3) };
        private readonly ComboBox cbMotivo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 6, 3, 3) };
        private readonly TextBox txtObservaciones = new() { MaxLength = DevolucionProveedor.MaximoObservaciones, Dock = DockStyle.Fill, Margin = new Padding(3, 6, 3, 3) };
        private readonly DataGridView dgv = new() { Dock = DockStyle.Fill };
        private readonly DataGridViewColumn colDevolver;
        private readonly Label lblTotal = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly Button btnRegistrar = new() { Text = "Registrar devolución", Size = new Size(210, 40) };
        private readonly CancellationTokenSource cts = new();
        private readonly int? proveedorInicial, recepcionId;
        private List<Fila> filas = [];
        private bool ocupado, cargando = true;

        public int DevolucionId { get; private set; }

        /// <param name="recepcionId">Para devolver sólo de esa entrega; el proveedor queda fijo.</param>
        public FrmNuevaDevolucionProveedor(int? proveedorId = null, int? recepcionId = null)
        {
            (proveedorInicial, this.recepcionId) = (proveedorId, recepcionId);
            Text = Titulo;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(1240, 600);
            MinimumSize = new Size(960, 460);

            GrillaHelper.ConfigurarListado(dgv);
            GrillaHelper.Columna(dgv, nameof(Fila.Titulo), "Libro", peso: 200);
            GrillaHelper.Columna(dgv, nameof(Fila.Entrega), "Entrega", peso: 290);
            Numerica(nameof(Fila.Recibidas), "Recibidas", 92);
            Numerica(nameof(Fila.YaDevueltas), "Ya devueltas", 114);
            Numerica(nameof(Fila.Stock), "Stock", 70);
            Numerica(nameof(Fila.Costo), "Costo", 100).DefaultCellStyle.Format = "N2";
            colDevolver = Numerica(nameof(Fila.Devolver), "Devolver", 92);
            dgv.ReadOnly = false;
            foreach (DataGridViewColumn c in dgv.Columns) c.ReadOnly = c != colDevolver;
            dgv.SelectionMode = DataGridViewSelectionMode.CellSelect;
            dgv.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

            var arriba = Renglon();
            arriba.Controls.AddRange([Etiqueta("Proveedor"), cbProveedor, Etiqueta("Motivo", 18), cbMotivo]);
            var observaciones = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 4) };
            observaciones.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            observaciones.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            observaciones.Controls.Add(Etiqueta("Observaciones"), 0, 0);
            observaciones.Controls.Add(txtObservaciones, 1, 0);

            var btnCancelar = new Button { Text = "Cancelar", Size = new Size(120, 40), DialogResult = DialogResult.Cancel, CausesValidation = false };
            var botones = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
            botones.Controls.AddRange([btnCancelar, btnRegistrar]);
            var pie = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            pie.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pie.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pie.Controls.Add(lblTotal, 0, 0);
            pie.Controls.Add(botones, 1, 0);

            var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
            cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cuerpo.Controls.Add(arriba, 0, 0);
            cuerpo.Controls.Add(observaciones, 0, 1);
            cuerpo.Controls.Add(dgv, 0, 2);
            cuerpo.Controls.Add(pie, 0, 3);
            Controls.Add(cuerpo);
            CancelButton = btnCancelar;

            cbMotivo.Items.AddRange(MotivoDevolucionProveedor.Todos.Select(m => new OpcionMotivo(m)).ToArray());
            cbMotivo.SelectedIndexChanged += (_, _) => Actualizar();
            cbProveedor.SelectedIndexChanged += async (_, _) => { if (!cargando) await CargarRecibidosAsync(); };
            btnRegistrar.Click += async (_, _) => await RegistrarAsync();
            dgv.CellValidating += ValidarCelda;
            dgv.CellEndEdit += (_, e) => { GrillaHelper.LimpiarErrorCelda(dgv, e.RowIndex, e.ColumnIndex); Actualizar(); };
            dgv.DataError += (_, e) => e.Cancel = true;
            dgv.CellFormatting += (_, e) =>
            {
                if (e.CellStyle != null && e.RowIndex >= 0 && dgv.Rows[e.RowIndex].DataBoundItem is Fila { Recibido.Maximo: 0 })
                    e.CellStyle.ForeColor = ScriptumTheme.TextoSuave;   // no queda en stock: se ve, pero no se puede devolver
            };
            Shown += async (_, _) => await IniciarAsync();
            FormClosing += (_, _) => cts.Cancel();
            Disposed += (_, _) => cts.Dispose();
            Actualizar();
        }

        /// <summary>Columna de ancho fijo: los números tienen que leerse enteros aunque la ventana sea angosta.</summary>
        private DataGridViewColumn Numerica(string propiedad, string titulo, int ancho)
        {
            var c = GrillaHelper.Columna(dgv, propiedad, titulo, derecha: true);
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            c.Width = FilasAdaptables.Px(this, ancho * 5 / 4);
            return c;
        }

        private ProveedorContactoDTO? ProveedorElegido => cbProveedor.SelectedItem as ProveedorContactoDTO;

        private async Task IniciarAsync()
        {
            await EjecutarAsync(async () =>
            {
                // También los dados de baja: se les puede devolver lo que entregaron.
                cbProveedor.DataSource = await OrdenReposicionService.Instancia.ObtenerProveedoresAsync(incluirInactivos: true, cts.Token);
                cbProveedor.SelectedItem = cbProveedor.Items.Cast<ProveedorContactoDTO>().FirstOrDefault(p => p.ProveedorId == proveedorInicial);
                cargando = false;
            }, "No se pudieron cargar los proveedores.");
            if (ProveedorElegido == null) return;
            await CargarRecibidosAsync();
            if (recepcionId != null && filas.Count == 0 && !IsDisposed)
            {
                MessageBox.Show(this, "De esta entrega ya no queda nada para devolver.", Titulo, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
        }

        private Task CargarRecibidosAsync() => EjecutarAsync(async () =>
        {
            filas = ProveedorElegido is not { } proveedor ? []
                : (await DevolucionProveedorService.Instancia.ObtenerRecibidosAsync(proveedor.ProveedorId, recepcionId, cts.Token)).Select(r => new Fila(r)).ToList();
            dgv.DataSource = filas;
            if (filas.FindIndex(f => f.Recibido.Maximo > 0) is >= 0 and var primera) dgv.CurrentCell = dgv.Rows[primera].Cells[colDevolver.Index];
        }, "No se pudo cargar lo que entregó el proveedor.");

        private void ValidarCelda(object? sender, DataGridViewCellValidatingEventArgs e)
        {
            if (e.ColumnIndex != colDevolver.Index || dgv.Rows[e.RowIndex].DataBoundItem is not Fila fila) return;
            string texto = Convert.ToString(e.FormattedValue)?.Trim() ?? string.Empty;
            int maximo = fila.Recibido.Maximo;
            if (int.TryParse(texto, out int cantidad) && cantidad >= 0 && cantidad <= maximo) return;
            e.Cancel = true;
            GrillaHelper.MostrarErrorCelda(dgv, e.RowIndex, e.ColumnIndex, maximo == 0
                ? "No queda ninguno en stock para devolver. Deje 0."
                : $"Ingrese una cantidad de 0 a {maximo}.");
        }

        private async Task RegistrarAsync()
        {
            if (ocupado || (dgv.IsCurrentCellInEditMode && !dgv.EndEdit())) return;
            if (ProveedorElegido is not { } proveedor || cbMotivo.SelectedItem is not OpcionMotivo motivo) return;
            var elegidas = filas.Where(f => f.Devolver > 0).ToList();
            if (elegidas.Count == 0) return;
            if (MessageBox.Show(this, $"Se van a devolver {elegidas.Sum(f => f.Devolver)} unidad(es) a {proveedor}. Salen del stock ahora.\n\n¿Registrar la devolución?",
                    Titulo, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            ResultadoOperacion? r = null;
            await EjecutarAsync(async () => r = await DevolucionProveedorService.Instancia.RegistrarAsync(new DevolucionProveedorSolicitud
            {
                ProveedorId = proveedor.ProveedorId,
                Motivo = motivo.Codigo,
                Observaciones = txtObservaciones.Text,
                Lineas = elegidas.Select(f => (f.Recibido.RenglonId, f.Devolver)).ToList(),
            }, cts.Token), "No se pudo registrar la devolución. No se modificó el stock.");
            if (r == null) return;
            if (!r.Exito)
            {
                MessageBox.Show(this, r.Mensaje, Titulo, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                await CargarRecibidosAsync();   // cambió el stock o lo que quedaba: hay que elegir sobre los números actuales
                return;
            }

            DevolucionId = r.Id;
            if (MessageBox.Show(this, r.Mensaje + "\n\n¿Guardar el comprobante en PDF para el proveedor?", Titulo,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                await EjecutarAsync(() => PanelDevolucionesProveedor.GuardarPdfAsync(this, r.Id, cts.Token), "No se pudo guardar el PDF. La devolución quedó registrada.");
            DialogResult = DialogResult.OK;
        }

        private void Actualizar()
        {
            int unidades = filas.Sum(f => f.Devolver);
            cbProveedor.Enabled = !ocupado && recepcionId == null;
            cbMotivo.Enabled = txtObservaciones.Enabled = dgv.Enabled = !ocupado;
            btnRegistrar.Enabled = !ocupado && unidades > 0 && cbMotivo.SelectedItem != null;
            lblTotal.Text = ocupado ? "Un momento…"
                : ProveedorElegido == null ? "Elija el proveedor para ver lo que entregó."
                : filas.Count == 0 ? "No hay entregas de este proveedor con libros para devolver."
                : unidades == 0 ? "Escriba en \"Devolver\" cuántos se devuelven de cada libro."
                : $"{unidades} {(unidades == 1 ? "unidad" : "unidades")} · Total a costo: {filas.Sum(f => f.Devolver * f.Costo):C2}" +
                  (cbMotivo.SelectedItem == null ? " · Falta elegir el motivo." : "");
        }

        private async Task EjecutarAsync(Func<Task> accion, string mensajeError)
        {
            if (ocupado) return;
            ocupado = UseWaitCursor = true;
            Actualizar();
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
                if (!IsDisposed) Actualizar();
            }
        }

        private static Label Etiqueta(string texto, int izquierda = 3) => new() { Text = texto, AutoSize = true, Margin = new Padding(izquierda, 11, 3, 3) };

        private static FlowLayoutPanel Renglon() => new() { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    }
}
