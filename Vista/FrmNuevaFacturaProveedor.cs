using Controladora;
using Modelo;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Alta de una factura de proveedor: se tildan las entregas que cubre y se copian los datos del papel. El total no se propone,
    /// para que la comparación con lo recibido sirva. Cierra con OK si se registró, y deja su id en <see cref="FacturaId"/>.
    /// </summary>
    public sealed class FrmNuevaFacturaProveedor : Form
    {
        private sealed class Fila(EntregaDeProveedorDTO e)
        {
            public int RecepcionId => e.RecepcionId;
            public string Orden => e.Orden;
            public DateTime Fecha => e.Fecha;
            public string? Remito => e.Remito;
            public int Unidades => e.Unidades;
            public decimal Importe => e.Importe;
            public bool Marcada { get; set; }
        }

        private const string Titulo = "Nueva factura de proveedor";
        private readonly ComboBox cbProveedor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 480, Margin = new Padding(3, 6, 3, 3) };
        private readonly TextBox txtNumero = new() { MaxLength = 20, Width = 190, Margin = new Padding(3, 6, 3, 3), PlaceholderText = "A 0003-00001245" };
        private readonly DateTimePicker dtFecha = Fecha(), dtVence = Fecha();
        private readonly NumericUpDown numOtros = Importe(-999_999_999m), numTotal = Importe(0m);
        private readonly TextBox txtObservaciones = new() { MaxLength = FacturaProveedor.MaximoObservaciones, Dock = DockStyle.Fill, Margin = new Padding(3, 6, 3, 3) };
        private readonly DataGridView dgv = new() { Dock = DockStyle.Fill };
        private readonly DataGridViewCheckBoxColumn colMarcada;
        private readonly Label lblResumen = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly Button btnRegistrar = new() { Text = "Registrar factura", Size = new Size(180, 40) };
        private readonly CancellationTokenSource cts = new();
        private readonly int? proveedorInicial;
        private List<Fila> filas = [];
        private bool ocupado, cargando = true;

        public int FacturaId { get; private set; }

        public FrmNuevaFacturaProveedor(int? proveedorId = null)
        {
            proveedorInicial = proveedorId;
            Text = Titulo;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(1080, 600);
            MinimumSize = new Size(900, 480);

            GrillaHelper.ConfigurarListado(dgv);
            colMarcada = new DataGridViewCheckBoxColumn
            {
                Name = nameof(Fila.Marcada), DataPropertyName = nameof(Fila.Marcada), HeaderText = "", FillWeight = 34, MinimumWidth = 40,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            };
            dgv.Columns.Add(colMarcada);
            PanelFacturasProveedor.ColumnasEntrega(dgv);

            var quien = Renglon();
            quien.Controls.AddRange([Etiqueta("Proveedor"), cbProveedor]);
            var datos = Renglon();
            datos.Controls.AddRange([Etiqueta("Número"), txtNumero, Etiqueta("Fecha", 18), dtFecha, Etiqueta("Vence", 18), dtVence]);
            var importes = Renglon();
            importes.Controls.AddRange([Etiqueta("Total de la factura"), numTotal, Etiqueta("Otros importes (flete, percepciones)", 18), numOtros]);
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
            pie.Controls.Add(lblResumen, 0, 0);
            pie.Controls.Add(botones, 1, 0);

            Control[] renglones = [quien, dgv, datos, importes, observaciones, pie];
            var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = renglones.Length, Padding = new Padding(12) };
            for (int i = 0; i < renglones.Length; i++)
            {
                cuerpo.RowStyles.Add(renglones[i] == dgv ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
                cuerpo.Controls.Add(renglones[i], 0, i);
            }
            Controls.Add(cuerpo);
            CancelButton = btnCancelar;

            dtFecha.MaxDate = DateTime.Today;
            dtVence.ShowCheckBox = true;
            dtVence.Checked = false;   // no todas traen vencimiento: se tilda si figura

            cbProveedor.SelectedIndexChanged += async (_, _) => { if (!cargando) await CargarEntregasAsync(); };
            btnRegistrar.Click += async (_, _) => await RegistrarAsync();
            dgv.CellClick += (_, e) => Marcar(e.RowIndex);
            dgv.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Space) return;
                Marcar(dgv.CurrentRow?.Index ?? -1);
                e.Handled = e.SuppressKeyPress = true;
            };
            txtNumero.TextChanged += (_, _) => Actualizar();
            txtNumero.Leave += (_, _) => txtNumero.Text = FacturaProveedor.NormalizarNumero(txtNumero.Text) ?? txtNumero.Text;
            foreach (var n in new[] { numTotal, numOtros })
            {
                n.ValueChanged += (_, _) => Actualizar();
                n.Enter += (_, _) => n.Select(0, n.Text.Length);
            }
            Shown += async (_, _) => await IniciarAsync();
            FormClosing += (_, _) => cts.Cancel();
            Disposed += (_, _) => cts.Dispose();
            Actualizar();
        }

        private ProveedorContactoDTO? ProveedorElegido => cbProveedor.SelectedItem as ProveedorContactoDTO;
        private List<Fila> Marcadas => filas.Where(f => f.Marcada).ToList();
        private decimal Diferencia => FacturaProveedor.Diferencia(numTotal.Value, numOtros.Value, Marcadas.Sum(f => f.Importe));

        private async Task IniciarAsync()
        {
            await EjecutarAsync(async () =>
            {
                // También los dados de baja: pueden mandar la factura de algo que ya entregaron.
                cbProveedor.DataSource = await OrdenReposicionService.Instancia.ObtenerProveedoresAsync(incluirInactivos: true, cts.Token);
                cbProveedor.SelectedItem = cbProveedor.Items.Cast<ProveedorContactoDTO>().FirstOrDefault(p => p.ProveedorId == proveedorInicial);
                cargando = false;
            }, "No se pudieron cargar los proveedores.");
            if (ProveedorElegido != null) await CargarEntregasAsync();
        }

        private Task CargarEntregasAsync() => EjecutarAsync(async () =>
        {
            filas = ProveedorElegido is not { } proveedor ? []
                : (await FacturaProveedorService.Instancia.ObtenerEntregasSinFacturarAsync(proveedor.ProveedorId, cts.Token)).Select(e => new Fila(e)).ToList();
            dgv.DataSource = filas;
        }, "No se pudieron cargar las entregas del proveedor.");

        private void Marcar(int fila)
        {
            if (ocupado || fila < 0 || dgv.Rows[fila].DataBoundItem is not Fila f) return;
            f.Marcada = !f.Marcada;
            dgv.InvalidateRow(fila);
            Actualizar();
        }

        private async Task RegistrarAsync()
        {
            if (ocupado || ProveedorElegido is not { } proveedor) return;
            if (numTotal.Value == 0)
            {
                MessageBox.Show(this, "Escriba el total de la factura.", Titulo, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                numTotal.Focus();
                return;
            }
            decimal diferencia = Diferencia;
            if (diferencia != 0 && MessageBox.Show(this,
                    $"El proveedor facturó {Math.Abs(diferencia):C2} de {(diferencia > 0 ? "más" : "menos")} que lo recibido.\n\n¿Registrar la factura igual? La diferencia queda a la vista en la lista.",
                    Titulo, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            ResultadoOperacion? r = null;
            await EjecutarAsync(async () => r = await FacturaProveedorService.Instancia.RegistrarAsync(new FacturaProveedorSolicitud
            {
                ProveedorId = proveedor.ProveedorId,
                Numero = txtNumero.Text,
                Fecha = dtFecha.Value.Date,
                Vencimiento = dtVence.Checked ? dtVence.Value.Date : null,
                Total = numTotal.Value,
                OtrosImportes = numOtros.Value,
                Observaciones = txtObservaciones.Text,
                Recepciones = Marcadas.Select(f => f.RecepcionId).ToList(),
                DiferenciaAceptada = diferencia,
            }, cts.Token), "No se pudo registrar la factura.");
            if (r == null) return;
            MessageBox.Show(this, r.Mensaje, Titulo, MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (r.Exito)
            {
                FacturaId = r.Id;
                DialogResult = DialogResult.OK;
                return;
            }

            // Las entregas pudieron cambiar en otro puesto: se leen otra vez, sin perder lo que sigue disponible.
            var marcadas = Marcadas.Select(f => f.RecepcionId).ToHashSet();
            await CargarEntregasAsync();
            foreach (var f in filas) f.Marcada = marcadas.Contains(f.RecepcionId);
            dgv.Invalidate();
            Actualizar();
        }

        private void Actualizar()
        {
            var marcadas = Marcadas;
            bool numeroValido = FacturaProveedor.NormalizarNumero(txtNumero.Text) != null;
            cbProveedor.Enabled = dgv.Enabled = txtNumero.Enabled = dtFecha.Enabled = dtVence.Enabled = numTotal.Enabled = numOtros.Enabled = txtObservaciones.Enabled = !ocupado;
            btnRegistrar.Enabled = !ocupado && marcadas.Count > 0 && numeroValido;   // el total se controla al registrar: hasta salir del campo no se sabe
            string recibido = $"Recibido: {marcadas.Sum(f => f.Importe):C2}";
            lblResumen.ForeColor = ScriptumTheme.Texto;
            if (ocupado) lblResumen.Text = "Un momento…";
            else if (ProveedorElegido == null) lblResumen.Text = "Elija el proveedor para ver sus entregas.";
            else if (filas.Count == 0) lblResumen.Text = "Este proveedor no tiene entregas sin facturar.";
            else if (marcadas.Count == 0) lblResumen.Text = "Tilde las entregas que cubre la factura.";
            else if (!numeroValido) lblResumen.Text = recibido + " · Falta el número, como A 0003-00001245.";
            else if (numTotal.Value == 0) lblResumen.Text = recibido + " · Falta el total.";
            else if (Diferencia is 0) lblResumen.Text = recibido + " · Coincide con la factura.";
            else
            {
                lblResumen.Text = $"{recibido} · Diferencia: {Math.Abs(Diferencia):C2} de {(Diferencia > 0 ? "más" : "menos")}.";
                lblResumen.ForeColor = Color.Firebrick;
            }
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

        private static DateTimePicker Fecha() => new() { Format = DateTimePickerFormat.Short, Width = 150, Margin = new Padding(3, 6, 3, 3) };

        private static NumericUpDown Importe(decimal minimo) => new()
        {
            Width = 170, DecimalPlaces = 2, ThousandsSeparator = true, Minimum = minimo, Maximum = 999_999_999m, TextAlign = HorizontalAlignment.Right, Margin = new Padding(3, 6, 3, 3),
        };

        private static Label Etiqueta(string texto, int izquierda = 3) => new() { Text = texto, AutoSize = true, Margin = new Padding(izquierda, 11, 3, 3) };

        private static FlowLayoutPanel Renglon() => new() { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    }
}
