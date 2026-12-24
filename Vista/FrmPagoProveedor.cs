using Controladora;
using Modelo;
using System.Globalization;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Pago a un proveedor. Al escribir el importe se reparte solo entre las facturas, primero las que vencen antes; también se
    /// puede tildar una factura o cambiar cuánto se paga de ella, y el importe se ajusta. Las notas de crédito tildadas descuentan.
    /// Cierra con OK si se registró.
    /// </summary>
    public sealed class FrmPagoProveedor : Form
    {
        private abstract class Fila(string numero, DateTime fecha, decimal maximo)
        {
            public string Numero { get; } = numero;
            public DateTime Fecha { get; } = fecha;
            /// <summary>Lo que falta pagar de la factura, o lo que queda de la nota.</summary>
            public decimal Maximo { get; } = maximo;
            /// <summary>Lo que se paga de la factura, o se usa de la nota. Nunca más que el máximo, aunque la grilla no llegue a validarlo.</summary>
            public decimal Importe { get => importe; set => importe = Math.Clamp(value, 0, Maximo); }
            public bool Marcada => Importe > 0;
            private decimal importe;
        }

        private sealed class FilaFactura(FacturaPorPagarDTO f) : Fila(f.Numero, f.Fecha, f.Pendiente)
        {
            public int Id => f.FacturaId;
            public DateTime? Vencimiento => f.Vencimiento;
            public decimal Total => f.Total;
        }

        private sealed class FilaNota(NotaDisponibleDTO n) : Fila(n.Numero, n.Fecha, n.Disponible)
        {
            public int Id => n.NotaId;
            public decimal Total => n.Importe;
        }

        private sealed record OpcionMedio(MedioPagoProveedor Medio)
        {
            public override string ToString() => Medio == MedioPagoProveedor.Efectivo ? "Efectivo de la caja" : Medio.ToString();
        }

        private const string Titulo = "Registrar pago";
        private readonly NumericUpDown numImporte = new()
        {
            Width = 180, DecimalPlaces = 2, ThousandsSeparator = true, Maximum = 0, TextAlign = HorizontalAlignment.Right, Margin = new Padding(3, 6, 3, 3),
        };
        private readonly ComboBox cbMedio = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210, Margin = new Padding(3, 6, 3, 3) };
        private readonly DateTimePicker dtFecha = new() { Format = DateTimePickerFormat.Short, Width = 150, Margin = new Padding(3, 6, 3, 3) };
        private readonly TextBox txtReferencia = new()
        {
            MaxLength = PagoProveedor.MaximoReferencia, Dock = DockStyle.Fill, Margin = new Padding(3, 6, 3, 3), PlaceholderText = "Número de transferencia, de cheque o de recibo (opcional)",
        };
        private readonly DataGridView dgvFacturas = new() { Dock = DockStyle.Fill }, dgvNotas = new() { Dock = DockStyle.Fill };
        private readonly Label lblNotas = new() { Text = "Notas de crédito para usar", AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
        private readonly Label lblResumen = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly Button btnRegistrar = new() { Text = Titulo, Size = new Size(180, 40) };
        private readonly TableLayoutPanel cuerpo;
        private readonly CancellationTokenSource cts = new();
        private readonly int proveedorId;
        private List<FilaFactura> facturas = [];
        private List<FilaNota> notas = [];
        private int? cajaId;
        private decimal enCaja;
        private bool ocupado, ajustando;

        public FrmPagoProveedor(int proveedorId, string proveedor)
        {
            this.proveedorId = proveedorId;
            Text = $"{Titulo} a {proveedor}";
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(1120, 600);
            MinimumSize = new Size(900, 480);

            ConfigurarGrilla(dgvFacturas, "Factura", "Falta pagar", "Pagar", conVencimiento: true);
            ConfigurarGrilla(dgvNotas, "Nota de crédito", "Disponible", "Usar", conVencimiento: false);

            var datos = Renglon();
            datos.Controls.AddRange([Etiqueta("Importe"), numImporte, Etiqueta("Con", 18), cbMedio, Etiqueta("Fecha", 18), dtFecha]);
            var referencia = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 4) };
            referencia.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            referencia.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            referencia.Controls.Add(Etiqueta("Referencia"), 0, 0);
            referencia.Controls.Add(txtReferencia, 1, 0);

            var btnCancelar = new Button { Text = "Cancelar", Size = new Size(120, 40), DialogResult = DialogResult.Cancel, CausesValidation = false };
            var botones = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
            botones.Controls.AddRange([btnCancelar, btnRegistrar]);
            var pie = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            pie.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pie.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pie.Controls.Add(lblResumen, 0, 0);
            pie.Controls.Add(botones, 1, 0);

            cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(12) };
            Control[] renglones = [datos, referencia, dgvFacturas, lblNotas, dgvNotas, pie];
            for (int i = 0; i < renglones.Length; i++)
            {
                cuerpo.RowStyles.Add(renglones[i] == dgvFacturas ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
                cuerpo.Controls.Add(renglones[i], 0, i);
            }
            Controls.Add(cuerpo);
            CancelButton = btnCancelar;

            dtFecha.MaxDate = DateTime.Today;
            cbMedio.Items.AddRange(Enum.GetValues<MedioPagoProveedor>().Select(m => (object)new OpcionMedio(m)).ToArray());
            cbMedio.SelectedIndexChanged += (_, _) =>
            {
                if (Medio == MedioPagoProveedor.Efectivo) dtFecha.Value = DateTime.Today;   // sale de la caja de hoy
                Actualizar();
            };
            numImporte.ValueChanged += (_, _) => { if (!ajustando) Repartir(); };
            // Lo escrito vale recién al salir del campo, y un botón deshabilitado no deja salir: mientras se escribe queda habilitado.
            numImporte.TextChanged += (_, _) => { if (!ajustando && !ocupado && numImporte.ContainsFocus) btnRegistrar.Enabled = facturas.Count > 0; };
            numImporte.Enter += (_, _) => numImporte.Select(0, numImporte.Text.Length);
            btnRegistrar.Click += async (_, _) => await RegistrarAsync();
            Shown += async (_, _) => await CargarAsync();
            FormClosing += (_, _) => cts.Cancel();
            Disposed += (_, _) => cts.Dispose();
            Actualizar();
        }

        private MedioPagoProveedor? Medio => (cbMedio.SelectedItem as OpcionMedio)?.Medio;
        private decimal Deuda => facturas.Sum(f => f.Maximo);
        private decimal Usado => notas.Sum(n => n.Importe);
        private decimal Cubierto => facturas.Sum(f => f.Importe);

        private void ConfigurarGrilla(DataGridView dgv, string numero, string maximo, string importe, bool conVencimiento)
        {
            GrillaHelper.ConfigurarListado(dgv);
            var marca = new DataGridViewCheckBoxColumn
            {
                Name = nameof(Fila.Marcada), DataPropertyName = nameof(Fila.Marcada), HeaderText = "", FillWeight = 34, MinimumWidth = 40, ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            };
            dgv.Columns.Add(marca);
            GrillaHelper.Columna(dgv, nameof(Fila.Numero), numero, peso: 170);
            GrillaHelper.Columna(dgv, nameof(Fila.Fecha), "Fecha", peso: 90, formato: "dd/MM/yyyy");
            if (conVencimiento) GrillaHelper.Columna(dgv, nameof(FilaFactura.Vencimiento), "Vence", peso: 90, formato: "dd/MM/yyyy");
            GrillaHelper.Columna(dgv, nameof(FilaFactura.Total), conVencimiento ? "Total" : "Importe", peso: 110, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgv, nameof(Fila.Maximo), maximo, peso: 110, formato: "N2", derecha: true);
            var editable = GrillaHelper.Columna(dgv, nameof(Fila.Importe), importe, peso: 120, formato: "N2", derecha: true);
            dgv.ReadOnly = false;
            foreach (DataGridViewColumn c in dgv.Columns) c.ReadOnly = c != editable;
            dgv.SelectionMode = DataGridViewSelectionMode.CellSelect;
            dgv.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

            dgv.CellClick += (_, e) => { if (e.ColumnIndex == marca.Index) Marcar(dgv, e.RowIndex); };
            dgv.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Space || dgv.IsCurrentCellInEditMode) return;
                Marcar(dgv, dgv.CurrentRow?.Index ?? -1);
                e.Handled = e.SuppressKeyPress = true;
            };
            dgv.CellValidating += (_, e) =>
            {
                if (e.ColumnIndex != editable.Index || !dgv.IsCurrentCellInEditMode || dgv.Rows[e.RowIndex].DataBoundItem is not Fila fila) return;
                if (Leer(e.FormattedValue) is decimal valor && valor >= 0 && valor <= fila.Maximo && decimal.Round(valor, 2) == valor) return;
                e.Cancel = true;
                GrillaHelper.MostrarErrorCelda(dgv, e.RowIndex, e.ColumnIndex, $"Ingrese un importe de 0 a {fila.Maximo:N2}.");
            };
            dgv.CellParsing += (_, e) =>
            {
                if (e.ColumnIndex != editable.Index || Leer(e.Value) is not decimal valor) return;
                (e.Value, e.ParsingApplied) = (valor, true);
            };
            dgv.CellEndEdit += (_, e) =>
            {
                GrillaHelper.LimpiarErrorCelda(dgv, e.RowIndex, e.ColumnIndex);
                CambioLaGrilla(dgv);
            };
            dgv.DataError += (_, e) => e.Cancel = true;
        }

        private static decimal? Leer(object? texto) =>
            string.IsNullOrWhiteSpace(Convert.ToString(texto)) ? 0m
            : decimal.TryParse(Convert.ToString(texto), NumberStyles.Number, CultureInfo.CurrentCulture, out decimal valor) ? valor : null;

        private Task CargarAsync() => EjecutarAsync(async () =>
        {
            var datos = await CuentaProveedorService.Instancia.ObtenerDatosPagoAsync(proveedorId, cts.Token);
            facturas = datos.Facturas.Select(f => new FilaFactura(f)).ToList();
            notas = datos.Notas.Select(n => new FilaNota(n)).ToList();
            (cajaId, enCaja) = (datos.CajaId, datos.EfectivoDisponible);
            dgvFacturas.DataSource = facturas;
            dgvNotas.DataSource = notas;
            lblNotas.Visible = dgvNotas.Visible = notas.Count > 0;
            cuerpo.RowStyles[cuerpo.GetRow(dgvNotas)] = notas.Count > 0 ? new RowStyle(SizeType.Percent, 45) : new RowStyle(SizeType.AutoSize);
            Repartir();
        }, "No se pudo cargar lo que falta pagar.");

        private void Marcar(DataGridView dgv, int indice)
        {
            if (ocupado || indice < 0 || dgv.Rows[indice].DataBoundItem is not Fila fila) return;
            // Una nota no puede descontar más que la deuda.
            fila.Importe = fila.Marcada ? 0 : fila is FilaNota ? Math.Min(fila.Maximo, Deuda - Usado) : fila.Maximo;
            CambioLaGrilla(dgv);
        }

        private void CambioLaGrilla(DataGridView dgv)
        {
            if (dgv == dgvNotas) Repartir();
            else PonerImporte(Cubierto - Usado);
        }

        /// <summary>Reparte el importe más las notas usadas entre las facturas. No admite más que la deuda.</summary>
        private void Repartir()
        {
            PonerImporte(numImporte.Value);
            var partes = PagoProveedor.Repartir(numImporte.Value + Usado, facturas.Select(f => f.Maximo).ToList());
            for (int i = 0; i < partes.Length; i++) facturas[i].Importe = partes[i];
            Actualizar();
        }

        private void PonerImporte(decimal importe)
        {
            ajustando = true;
            numImporte.Maximum = Math.Max(0, Deuda - Usado);
            numImporte.Value = Math.Clamp(importe, 0, numImporte.Maximum);
            ajustando = false;
            Actualizar();
        }

        private async Task RegistrarAsync()
        {
            if (ocupado || !dgvFacturas.EndEdit() || !dgvNotas.EndEdit()) return;
            decimal importe = numImporte.Value;   // toma lo que se estaba escribiendo
            Actualizar();
            if (Impedimento() != null) return;
            string con = importe == 0 ? "sólo con notas de crédito, sin dinero" : $"{importe:C2} en {(Medio == MedioPagoProveedor.Efectivo ? $"efectivo de la caja #{cajaId}" : cbMedio.Text.ToLower())}";
            if (importe > 0 && Medio == MedioPagoProveedor.Otro) con = $"{importe:C2} por otro medio";
            if (MessageBox.Show(this, $"Se va a registrar un pago {(importe == 0 ? con : "de " + con)}.\n\n¿Continuar?", Titulo,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            ResultadoOperacion? r = null;
            await EjecutarAsync(async () => r = await CuentaProveedorService.Instancia.RegistrarPagoAsync(new PagoProveedorSolicitud
            {
                ProveedorId = proveedorId,
                Fecha = dtFecha.Value.Date,
                Medio = importe > 0 ? Medio : null,
                Importe = importe,
                Referencia = txtReferencia.Text,
                Facturas = facturas.Where(f => f.Marcada).Select(f => (f.Id, f.Importe)).ToList(),
                Notas = notas.Where(n => n.Marcada).Select(n => (n.Id, n.Importe)).ToList(),
            }, cts.Token), "No se pudo registrar el pago.");
            if (r == null) return;
            MessageBox.Show(this, r.Mensaje, Titulo, MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (r.Exito) DialogResult = DialogResult.OK;
            else await CargarAsync();   // cambió lo que falta o la caja: se reparte otra vez sobre los números actuales
        }

        /// <summary>Qué falta para poder registrar, o null.</summary>
        private string? Impedimento()
        {
            if (facturas.Count == 0) return "No tiene facturas sin pagar.";
            if (Cubierto == 0) return "Escriba el importe, o tilde las facturas que se pagan.";
            if (Cubierto < numImporte.Value + Usado) return $"Las notas de crédito superan lo que se paga por {numImporte.Value + Usado - Cubierto:C2}. Tilde otra factura o use menos.";
            if (numImporte.Value == 0) return null;
            if (Medio == null) return "Elija con qué se paga.";
            if (Medio != MedioPagoProveedor.Efectivo) return null;
            if (cajaId == null) return "No hay una caja abierta para pagar en efectivo.";
            return numImporte.Value > enCaja ? $"En la caja #{cajaId} hay {enCaja:C2}: no alcanza." : null;
        }

        private void Actualizar()
        {
            dgvFacturas.Invalidate();
            dgvNotas.Invalidate();
            numImporte.Enabled = dgvFacturas.Enabled = dgvNotas.Enabled = !ocupado;
            cbMedio.Enabled = txtReferencia.Enabled = !ocupado;
            dtFecha.Enabled = !ocupado && (numImporte.Value == 0 || Medio != MedioPagoProveedor.Efectivo);
            string? impedimento = ocupado ? "Un momento…" : Impedimento();
            btnRegistrar.Enabled = impedimento == null;
            string cubre = Cubierto == 0 ? $"Se le deben {Deuda:C2}."
                : $"Cubre {Cubierto:C2}" + (Usado > 0 ? $": {numImporte.Value:C2} más {Usado:C2} en notas de crédito" : "") + $". Quedan {Deuda - Cubierto:C2}.";
            lblResumen.Text = ocupado || facturas.Count == 0 ? impedimento : cubre + (impedimento == null ? "" : " " + impedimento);
            lblResumen.ForeColor = ScriptumTheme.Texto;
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
