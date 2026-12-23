using Controladora;
using Modelo;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Mínimo, punto y óptimo sugeridos según las ventas. Muestra lo actual y lo sugerido, y aplica sólo los libros que se
    /// marcan. Cierra con OK si cambió algo, para que el inventario se vuelva a leer.
    /// </summary>
    public sealed class DlgSugerirParametros : Form
    {
        private sealed class Fila(SugerenciaParametrosDTO s)
        {
            public SugerenciaParametrosDTO Sugerencia { get; } = s;
            public bool Marcado { get; set; }
            public string Titulo => Sugerencia.Titulo;
            public string Proveedor => Sugerencia.Proveedor ?? "—";
            public string Plazo => Sugerencia.PlazoEntregaDias?.ToString() ?? "—";
            public int Vendidas => Sugerencia.Vendidas;
            public string Minimo => Sugerencia.Minimo;
            public string Punto => Sugerencia.Punto;
            public string Optimo => Sugerencia.Optimo;
            public string? Aviso => Sugerencia.Aviso;
        }

        private readonly NumericUpDown numPeriodo = Numero(CriterioReposicion.PeriodoMinimo, CriterioReposicion.PeriodoMaximo, new CriterioReposicion().PeriodoDias);
        private readonly NumericUpDown numMargen = Numero(0, CriterioReposicion.MargenMaximo, new CriterioReposicion().MargenDias);
        private readonly NumericUpDown numCobertura = Numero(CriterioReposicion.CoberturaMinima, CriterioReposicion.CoberturaMaxima, new CriterioReposicion().CoberturaDias);
        private readonly Button btnRecalcular = new() { Text = "Recalcular", Size = new Size(130, 38), Margin = new Padding(12, 3, 3, 3) };
        private readonly ComboBox cbMostrar = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, Margin = new Padding(3, 6, 12, 3) };
        private readonly Button btnMarcar = new() { Text = "Marcar todos", Size = new Size(150, 38) };
        private readonly Button btnDesmarcar = new() { Text = "Desmarcar", Size = new Size(130, 38) };
        private readonly DataGridView dgv = new() { Dock = DockStyle.Fill };
        private readonly Label lblResumen = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly Button btnAplicar = new() { Size = new Size(210, 40) };
        private readonly CancellationTokenSource cts = new();
        private readonly DataGridViewCheckBoxColumn colMarcado;

        private List<Fila> filas = [];
        private CriterioReposicion? calculado;   // con qué números se armó la lista; null si todavía no hay
        private bool ocupado;

        public DlgSugerirParametros()
        {
            Text = "Sugerir parámetros según las ventas";
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(1280, 640);
            MinimumSize = new Size(1040, 460);

            GrillaHelper.ConfigurarListado(dgv);
            colMarcado = new DataGridViewCheckBoxColumn
            {
                Name = nameof(Fila.Marcado), DataPropertyName = nameof(Fila.Marcado), HeaderText = "", FillWeight = 34, MinimumWidth = 40,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            };
            dgv.Columns.Add(colMarcado);
            GrillaHelper.Columna(dgv, nameof(Fila.Titulo), "Libro", peso: 230);
            GrillaHelper.Columna(dgv, nameof(Fila.Proveedor), "Proveedor", peso: 170);
            Numerica(nameof(Fila.Plazo), "Plazo", 64);
            Numerica(nameof(Fila.Vendidas), "Vendidos", 88);
            Numerica(nameof(Fila.Minimo), "Mínimo", 80);
            Numerica(nameof(Fila.Punto), "Punto", 80);
            Numerica(nameof(Fila.Optimo), "Óptimo", 90);
            GrillaHelper.Columna(dgv, nameof(Fila.Aviso), "Aviso", peso: 260);

            var criterio = Renglon();
            criterio.Controls.AddRange(
            [
                Etiqueta("Ventas de los últimos"), numPeriodo, Etiqueta("días"),
                Etiqueta("Margen", 18), numMargen, Etiqueta("días"),
                Etiqueta("Cobertura", 18), numCobertura, Etiqueta("días"), btnRecalcular,
            ]);
            var mostrar = Renglon();
            mostrar.Controls.AddRange([Etiqueta("Mostrar"), cbMostrar, btnMarcar, btnDesmarcar]);

            var btnCerrar = new Button { Text = "Cerrar", Size = new Size(110, 40), DialogResult = DialogResult.Cancel };
            var botones = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
            botones.Controls.AddRange([btnCerrar, btnAplicar]);
            var pie = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            pie.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pie.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pie.Controls.Add(lblResumen, 0, 0);
            pie.Controls.Add(botones, 1, 0);

            var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
            cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cuerpo.Controls.Add(criterio, 0, 0);
            cuerpo.Controls.Add(mostrar, 0, 1);
            cuerpo.Controls.Add(dgv, 0, 2);
            cuerpo.Controls.Add(pie, 0, 3);
            Controls.Add(cuerpo);
            CancelButton = btnCerrar;

            cbMostrar.Items.AddRange(["Con cambios", "Sin sugerencia", "Todos"]);
            cbMostrar.SelectedIndex = 0;
            cbMostrar.SelectedIndexChanged += (_, _) => MostrarFilas();
            foreach (var n in new[] { numPeriodo, numMargen, numCobertura }) n.ValueChanged += (_, _) => ActualizarAcciones();
            btnRecalcular.Click += async (_, _) => await CalcularAsync();
            btnMarcar.Click += (_, _) => Marcar(true);
            btnDesmarcar.Click += (_, _) => Marcar(false);
            btnAplicar.Click += async (_, _) => await AplicarAsync();

            // La grilla es de sólo lectura: la casilla se cambia con un clic en la celda o con la barra espaciadora.
            dgv.CellClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == colMarcado.Index) Alternar(e.RowIndex); };
            dgv.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Space || dgv.SelectedRows.Count != 1) return;
                Alternar(dgv.SelectedRows[0].Index);
                e.Handled = true;
            };
            dgv.CellFormatting += (_, e) =>
            {
                if (e.CellStyle != null && e.RowIndex >= 0 && dgv.Rows[e.RowIndex].DataBoundItem is Fila { Sugerencia.Sugerido: null })
                    e.CellStyle.ForeColor = ScriptumTheme.TextoSuave;
            };

            dgv.CellPainting += (_, e) =>
            {
                // Sin casilla en los libros que no se pueden marcar.
                if (e.RowIndex < 0 || e.ColumnIndex != colMarcado.Index || dgv.Rows[e.RowIndex].DataBoundItem is not Fila { Sugerencia.HayCambios: false }) return;
                e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
                e.Handled = true;
            };

            Shown += async (_, _) => await CalcularAsync();
            FormClosing += (_, _) => cts.Cancel();
            Disposed += (_, _) => cts.Dispose();
            ActualizarAcciones();
        }

        /// <summary>Columna de ancho fijo: lo actual y lo sugerido tienen que leerse enteros aunque la ventana sea angosta.</summary>
        private void Numerica(string propiedad, string titulo, int ancho)
        {
            var c = GrillaHelper.Columna(dgv, propiedad, titulo, derecha: true);
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            c.Width = FilasAdaptables.Px(this, ancho * 5 / 4);
        }

        private CriterioReposicion Elegido => new((int)numPeriodo.Value, (int)numMargen.Value, (int)numCobertura.Value);
        private List<Fila> Marcadas => filas.Where(f => f.Marcado).ToList();

        private async Task CalcularAsync()
        {
            var criterio = Elegido;
            await EjecutarAsync(async () =>
            {
                var sugerencias = await InventarioService.Instancia.SugerirParametrosAsync(criterio, cts.Token);
                filas = sugerencias.Select(s => new Fila(s)).ToList();
                calculado = criterio;
                MostrarFilas();
            }, "No se pudieron calcular las sugerencias.");
        }

        private async Task AplicarAsync()
        {
            var elegidas = Marcadas;
            if (elegidas.Count == 0 || calculado != Elegido) return;
            string cuantos = elegidas.Count == 1 ? $"\"{elegidas[0].Titulo}\"" : $"{elegidas.Count} libros";
            if (MessageBox.Show(this, $"¿Cambiar el mínimo, el punto de reposición y el óptimo de {cuantos}?", "Sugerir parámetros",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            await EjecutarAsync(async () =>
            {
                var r = await InventarioService.Instancia.AplicarParametrosAsync(elegidas
                    .Select(f => new CambioParametros(f.Sugerencia.LibroId, f.Titulo, f.Sugerencia.Actual, f.Sugerencia.Sugerido!)).ToList(), cts.Token);
                MessageBox.Show(this, r.Mensaje, "Sugerir parámetros", MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (r.Exito || r.Desactualizada) DialogResult = DialogResult.OK;   // los datos de esta lista ya no son los actuales
            }, "No se pudieron guardar los parámetros. No se cambió ningún libro.");
        }

        private void MostrarFilas()
        {
            dgv.DataSource = filas.Where(f => cbMostrar.SelectedIndex switch
            {
                0 => f.Sugerencia.HayCambios,
                1 => f.Sugerencia.Sugerido == null,
                _ => true,
            }).ToList();
            ActualizarAcciones();
        }

        private void Alternar(int indice)
        {
            if (ocupado || dgv.Rows[indice].DataBoundItem is not Fila { Sugerencia.HayCambios: true } fila) return;
            fila.Marcado = !fila.Marcado;
            dgv.InvalidateRow(indice);
            ActualizarAcciones();
        }

        private void Marcar(bool valor)
        {
            foreach (var f in filas.Where(f => f.Sugerencia.HayCambios)) f.Marcado = valor;
            dgv.Invalidate();
            ActualizarAcciones();
        }

        private void ActualizarAcciones()
        {
            int marcadas = Marcadas.Count, cambios = filas.Count(f => f.Sugerencia.HayCambios), sin = filas.Count(f => f.Sugerencia.Sugerido == null);
            bool vigente = calculado != null && calculado == Elegido;

            btnRecalcular.Enabled = numPeriodo.Enabled = numMargen.Enabled = numCobertura.Enabled = cbMostrar.Enabled = !ocupado;
            btnMarcar.Enabled = !ocupado && marcadas < cambios && cbMostrar.SelectedIndex != 1;   // no se marca lo que no se está viendo
            btnDesmarcar.Enabled = !ocupado && marcadas > 0;
            btnAplicar.Enabled = !ocupado && vigente && marcadas > 0;
            btnAplicar.Text = marcadas == 0 ? "Aplicar" : marcadas == 1 ? "Aplicar a 1 libro" : $"Aplicar a {marcadas} libros";
            lblResumen.Text = ocupado ? "Un momento…"
                : calculado == null ? string.Empty
                : !vigente ? "Cambiaron los números: presione Recalcular."
                : $"{cambios} con cambios · {filas.Count - cambios - sin} sin cambios · {sin} sin sugerencia";
        }

        private async Task EjecutarAsync(Func<Task> accion, string mensajeError)
        {
            if (ocupado) return;
            ocupado = UseWaitCursor = true;
            ActualizarAcciones();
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
                if (!IsDisposed) ActualizarAcciones();
            }
        }

        private static NumericUpDown Numero(int minimo, int maximo, int valor) =>
            new() { Minimum = minimo, Maximum = maximo, Value = valor, Width = 76, TextAlign = HorizontalAlignment.Right, Margin = new Padding(3, 7, 3, 3) };

        private static Label Etiqueta(string texto, int izquierda = 3) => new() { Text = texto, AutoSize = true, Margin = new Padding(izquierda, 11, 3, 3) };

        private static FlowLayoutPanel Renglon() => new() { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    }
}
