using Controladora;
using Modelo;
using System.Globalization;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Precios de venta de los libros cuyo costo cambió en una entrega. Propone uno que conserva el margen; se puede corregir a
    /// mano, y sólo se cambian los marcados. Los aumentos vienen marcados y las bajas no.
    /// </summary>
    public sealed class DlgRevisarPrecios : Form
    {
        private sealed class Fila(RevisionPrecioDTO libro)
        {
            public RevisionPrecioDTO Libro { get; } = libro;
            public bool Marcado { get; set; }
            /// <summary>true si se escribió a mano: cambiar el redondeo no lo pisa.</summary>
            public bool Escrito { get; set; }
            public decimal? PrecioNuevo { get; set; }
            /// <summary>Hay un precio válido y distinto del actual. Se mira también acá porque la grilla puede no llegar a validarlo.</summary>
            public bool SePuedeMarcar => Libro.SePuede && PrecioNuevo is decimal p && p != Libro.PrecioActual && EsValido(p);
            public bool EsValido(decimal precio) =>
                precio > Libro.CostoRecibido && precio <= RevisionPrecioDTO.PrecioMaximo && decimal.Round(precio, 2) == precio;
            public string Titulo => Libro.Titulo;
            public string Costo => $"{Libro.CostoAnterior:N2} → {Libro.CostoRecibido:N2}";
            public decimal Precio => Libro.PrecioActual;
            public string Margen => $"{Porcentaje(Libro.CostoAnterior, Libro.PrecioAnterior)} → {Porcentaje(Libro.CostoActual, Libro.PrecioActual)}";
            public string? Aviso => Libro.Aviso;

            private static string Porcentaje(decimal costo, decimal precio) => RevisionPrecioDTO.Margen(costo, precio)?.ToString("P1") ?? "—";
        }

        private const string Titulo = "Revisar precios";
        private readonly ComboBox cbRedondeo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90, Margin = new Padding(3, 6, 12, 3) };
        private readonly DataGridView dgv = new() { Dock = DockStyle.Fill };
        private readonly Label lblResumen = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly Button btnAplicar = new() { Size = new Size(210, 40) };
        private readonly DataGridViewCheckBoxColumn colMarcado;
        private readonly DataGridViewColumn colNuevo;
        private readonly CancellationTokenSource cts = new();
        private readonly int recepcionId;
        private List<Fila> filas = [];
        private bool ocupado;

        public DlgRevisarPrecios(int recepcionId, string orden, string? proveedor)
        {
            this.recepcionId = recepcionId;
            Text = $"{Titulo}: {orden}" + (string.IsNullOrWhiteSpace(proveedor) ? "" : $", {proveedor}");
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(1240, 480);
            MinimumSize = new Size(1040, 360);

            GrillaHelper.ConfigurarListado(dgv);
            colMarcado = new DataGridViewCheckBoxColumn
            {
                Name = nameof(Fila.Marcado), DataPropertyName = nameof(Fila.Marcado), HeaderText = "", FillWeight = 34, MinimumWidth = 40,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            };
            dgv.Columns.Add(colMarcado);
            GrillaHelper.Columna(dgv, nameof(Fila.Titulo), "Libro", peso: 210);
            Numerica(nameof(Fila.Costo), "Costo", 176);
            Numerica(nameof(Fila.Precio), "Precio actual", 104, "N2");
            Numerica(nameof(Fila.Margen), "Margen", 132);
            colNuevo = Numerica(nameof(Fila.PrecioNuevo), "Precio nuevo", 104, "N2");
            GrillaHelper.Columna(dgv, nameof(Fila.Aviso), "Aviso", peso: 270);
            dgv.ReadOnly = false;
            foreach (DataGridViewColumn c in dgv.Columns) c.ReadOnly = c != colNuevo;
            dgv.SelectionMode = DataGridViewSelectionMode.CellSelect;
            dgv.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

            var renglon = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
            renglon.Controls.AddRange(
            [
                Etiqueta("El costo cambió. El precio propuesto conserva el margen que tenía cada libro."), Etiqueta("Redondear a $", 24), cbRedondeo,
            ]);

            var btnCerrar = new Button { Text = "Ahora no", Size = new Size(120, 40), DialogResult = DialogResult.Cancel, CausesValidation = false };
            var botones = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
            botones.Controls.AddRange([btnCerrar, btnAplicar]);
            var pie = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            pie.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pie.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pie.Controls.Add(lblResumen, 0, 0);
            pie.Controls.Add(botones, 1, 0);

            var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
            cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cuerpo.Controls.Add(renglon, 0, 0);
            cuerpo.Controls.Add(dgv, 0, 1);
            cuerpo.Controls.Add(pie, 0, 2);
            Controls.Add(cuerpo);
            CancelButton = btnCerrar;

            cbRedondeo.Items.AddRange(RevisionPrecioDTO.Redondeos.Cast<object>().ToArray());
            cbRedondeo.SelectedItem = RevisionPrecioDTO.RedondeoHabitual;
            cbRedondeo.SelectedIndexChanged += (_, _) => Proponer();
            btnAplicar.Click += async (_, _) => await AplicarAsync();
            ConfigurarEdicion();

            Shown += async (_, _) => await CargarAsync();
            FormClosing += (_, _) => cts.Cancel();
            Disposed += (_, _) => cts.Dispose();
            Actualizar();
        }

        private int Redondeo => cbRedondeo.SelectedItem is int r ? r : RevisionPrecioDTO.RedondeoHabitual;
        private List<Fila> Marcadas => filas.Where(f => f.Marcado).ToList();
        private Fila? FilaEn(int indice) => indice >= 0 && indice < dgv.Rows.Count ? dgv.Rows[indice].DataBoundItem as Fila : null;

        /// <summary>Columna de ancho fijo: los importes tienen que leerse enteros aunque la ventana sea angosta.</summary>
        private DataGridViewColumn Numerica(string propiedad, string titulo, int ancho, string? formato = null)
        {
            var c = GrillaHelper.Columna(dgv, propiedad, titulo, formato: formato, derecha: true);
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            c.Width = FilasAdaptables.Px(this, ancho * 5 / 4);
            return c;
        }

        private void ConfigurarEdicion()
        {
            dgv.CellClick += (_, e) => { if (e.ColumnIndex == colMarcado.Index) Alternar(e.RowIndex); };
            dgv.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Space || dgv.IsCurrentCellInEditMode) return;
                Alternar(dgv.CurrentRow?.Index ?? -1);
                e.Handled = e.SuppressKeyPress = true;
            };
            dgv.CellBeginEdit += (_, e) => e.Cancel = ocupado || FilaEn(e.RowIndex) is not { Libro.SePuede: true };
            dgv.CellValidating += (_, e) =>
            {
                if (e.ColumnIndex != colNuevo.Index || !dgv.IsCurrentCellInEditMode || FilaEn(e.RowIndex) is not { } fila || EstaVacio(e.FormattedValue)) return;
                if (Leer(e.FormattedValue) is decimal precio && fila.EsValido(precio)) return;
                e.Cancel = true;
                GrillaHelper.MostrarErrorCelda(dgv, e.RowIndex, e.ColumnIndex, $"El precio tiene que ser mayor que el costo ({fila.Libro.CostoRecibido:N2}). Déjelo vacío para no cambiarlo.");
            };
            dgv.CellParsing += (_, e) =>
            {
                if (e.ColumnIndex != colNuevo.Index) return;
                (e.Value, e.ParsingApplied) = (EstaVacio(e.Value) ? null : Leer(e.Value), true);
            };
            dgv.CellValueChanged += (_, e) =>
            {
                if (e.ColumnIndex != colNuevo.Index || FilaEn(e.RowIndex) is not { } fila) return;
                fila.Escrito = fila.PrecioNuevo != null;
                fila.Marcado = fila.SePuedeMarcar;   // escribir un precio es elegirlo
            };
            dgv.CellEndEdit += (_, e) =>
            {
                GrillaHelper.LimpiarErrorCelda(dgv, e.RowIndex, e.ColumnIndex);
                dgv.InvalidateRow(e.RowIndex);
                Actualizar();
            };
            dgv.DataError += (_, e) => e.Cancel = true;
            dgv.CellFormatting += (_, e) =>
            {
                if (e.CellStyle == null || FilaEn(e.RowIndex) is not { } fila) return;
                if (!fila.Libro.SePuede) e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = ScriptumTheme.TextoSuave;
                else if (e.ColumnIndex == colNuevo.Index) e.CellStyle.BackColor = Color.FromArgb(255, 252, 225);
                else if (fila.Aviso is RevisionPrecioDTO.BajoCosto or RevisionPrecioDTO.SinGanancia && e.ColumnIndex > dgv.Columns[nameof(Fila.Titulo)]!.Index)
                    e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = Color.Firebrick;
            };
            dgv.CellPainting += (_, e) =>
            {
                // Sin casilla en los libros que no se pueden marcar.
                if (e.ColumnIndex != colMarcado.Index || FilaEn(e.RowIndex) is not { SePuedeMarcar: false }) return;
                e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
                e.Handled = true;
            };
        }

        private static bool EstaVacio(object? texto) => string.IsNullOrWhiteSpace(Convert.ToString(texto));

        private static decimal? Leer(object? texto) =>
            decimal.TryParse(Convert.ToString(texto), NumberStyles.Number, CultureInfo.CurrentCulture, out decimal valor) ? valor : null;

        private Task CargarAsync() => EjecutarAsync(async () =>
        {
            filas = (await PreciosService.Instancia.ObtenerAsync(recepcionId, cts.Token)).Select(l => new Fila(l)).ToList();
            Proponer();
            foreach (var f in filas) f.Marcado = f.SePuedeMarcar && f.Libro.CostoRecibido > f.Libro.CostoAnterior;
            dgv.DataSource = filas;
        }, "No se pudieron cargar los libros.");

        private void Proponer()
        {
            foreach (var f in filas.Where(f => !f.Escrito))
            {
                f.PrecioNuevo = f.Libro.Proponer(Redondeo);
                f.Marcado &= f.SePuedeMarcar;
            }
            dgv.Invalidate();
            Actualizar();
        }

        private void Alternar(int indice)
        {
            if (ocupado || FilaEn(indice) is not { SePuedeMarcar: true } fila) return;
            fila.Marcado = !fila.Marcado;
            dgv.InvalidateRow(indice);
            Actualizar();
        }

        private async Task AplicarAsync()
        {
            if (ocupado || (dgv.IsCurrentCellInEditMode && !dgv.EndEdit())) return;
            var elegidas = Marcadas;
            if (elegidas.Count == 0) return;
            string cuantos = elegidas.Count == 1 ? $"\"{elegidas[0].Titulo}\" a $ {elegidas[0].PrecioNuevo:N2}" : $"{elegidas.Count} libros";
            if (MessageBox.Show(this, $"¿Cambiar el precio de venta de {cuantos}?", Titulo, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            ResultadoOperacion? r = null;
            await EjecutarAsync(async () => r = await PreciosService.Instancia.AplicarAsync(recepcionId,
                elegidas.Select(f => new CambioPrecio(f.Libro.LibroId, f.PrecioNuevo!.Value)).ToList(), cts.Token),
                "No se pudieron guardar los precios. No se cambió ninguno.");
            if (r == null) return;
            MessageBox.Show(this, r.Mensaje, Titulo, MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (r.Exito) DialogResult = DialogResult.OK;
            else if (r.Desactualizada) await CargarAsync();
        }

        private void Actualizar()
        {
            int marcadas = Marcadas.Count, aMano = filas.Count(f => f.Libro.SePuede && f.PrecioNuevo == null), no = filas.Count(f => !f.Libro.SePuede);
            cbRedondeo.Enabled = !ocupado;
            btnAplicar.Enabled = !ocupado && marcadas > 0;
            btnAplicar.Text = marcadas == 0 ? "Cambiar precios" : marcadas == 1 ? "Cambiar 1 precio" : $"Cambiar {marcadas} precios";
            lblResumen.Text = ocupado ? "Un momento…"
                : string.Join(" · ", new[]
                {
                    filas.Count == 1 ? "1 libro" : $"{filas.Count} libros",
                    aMano > 0 ? $"{aMano} sin precio propuesto" : null,
                    no > 0 ? $"{no} ya no se puede{(no == 1 ? "" : "n")} revisar desde acá" : null,
                }.Where(t => t != null));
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
    }
}
