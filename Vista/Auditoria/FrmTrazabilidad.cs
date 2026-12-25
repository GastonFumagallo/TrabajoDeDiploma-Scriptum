using Controladora;
using Modelo;
using Vista.Comun;

namespace Vista.Auditoria
{
    /// <summary>
    /// Historial de un registro auditado: su estado original, su estado actual y todas sus transformaciones, con usuario,
    /// fecha y valores anteriores y nuevos. La comparten los libros, las fichas de clientes y proveedores y los usuarios y
    /// grupos; cada una define qué se busca, cómo se carga y si agrega columnas.
    /// </summary>
    public abstract class FrmTrazabilidad<TItem> : Form where TItem : class
    {
        /// <summary>Lo que se muestra de un registro. <paramref name="Historial"/> va del cambio más nuevo al más viejo.</summary>
        protected sealed record Datos(string Titulo, bool AltaRegistrada, List<EstadoCampoDTO> Estado, System.Collections.IList Historial);

        protected AuditoriaService Servicio { get; } = AuditoriaService.Instancia;
        private readonly string entidad;
        private readonly TItem? inicial;

        private readonly TextBox txtBuscar = new() { Width = 300 };
        private readonly Button btnBuscar = new() { Text = "Buscar", AutoSize = true, MinimumSize = new Size(0, 30) };
        private readonly ComboBox cbItem = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 480 };
        private readonly Label lblTitulo = new() { Dock = DockStyle.Top, Height = 34, Font = new Font("Segoe UI", 12F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0) };
        private readonly Label lblAclaracion = new() { Dock = DockStyle.Top, Height = 24, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0) };
        private readonly DataGridView dgvEstado = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvHistorial = new() { Dock = DockStyle.Fill };
        private readonly Button btnImprimir = new() { Text = "Imprimir historial", AutoSize = true, MinimumSize = new Size(0, 32) };
        private readonly Button btnCerrar = new() { Text = "Cerrar", AutoSize = true, Height = 32, DialogResult = DialogResult.Cancel };
        private readonly CancellationTokenSource cts = new();
        private Font? fuenteModificado;
        /// <summary>Número de la última carga pedida: una respuesta anterior que llega tarde no pisa a lo que se eligió.</summary>
        private int pedido;

        /// <param name="entidad">En singular y con artículo, para los mensajes: "el libro".</param>
        /// <param name="inicial">Registro con que se abre, o null para elegirlo en la ventana.</param>
        protected FrmTrazabilidad(string titulo, string entidad, string etiqueta, string ayudaBusqueda, TItem? inicial)
        {
            this.entidad = entidad;
            this.inicial = inicial;
            Text = titulo;
            txtBuscar.PlaceholderText = ayudaBusqueda;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1150, 780);
            MinimumSize = new Size(900, 600);
            CancelButton = btnCerrar;
            Armar(etiqueta);

            btnBuscar.Click += async (_, _) => await BuscarYMostrarAsync(null);
            txtBuscar.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await BuscarYMostrarAsync(null); } };
            cbItem.SelectedIndexChanged += async (_, _) => { if (cbItem.SelectedItem is TItem elegido) await MostrarAsync(elegido); };
            btnImprimir.Click += (_, _) => ImpresorGrilla.Previsualizar(this, dgvHistorial, "Trazabilidad — " + lblTitulo.Text, lblAclaracion.Text,
                listado: "Trazabilidad — " + lblTitulo.Text, filtros: null);
            Load += async (_, _) => await BuscarYMostrarAsync(inicial);
            FormClosing += (_, _) => cts.Cancel();
            Disposed += (_, _) => { cts.Dispose(); fuenteModificado?.Dispose(); };
        }

        protected abstract Task<List<TItem>> BuscarAsync(string texto, CancellationToken ct);
        protected abstract Task<Datos?> CargarAsync(TItem item, CancellationToken ct);
        protected abstract bool EsElMismo(TItem a, TItem b);
        /// <summary>Columnas propias, después de las comunes.</summary>
        protected virtual void AgregarColumnas(DataGridView historial) { }

        private void Armar(string etiqueta)
        {
            var busqueda = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 8, 8, 6), WrapContents = false };
            busqueda.Controls.AddRange(new Control[]
            {
                new Label { Text = "Buscar", AutoSize = true, Margin = new Padding(0, 6, 4, 0) }, txtBuscar, btnBuscar,
                new Label { Text = etiqueta, AutoSize = true, Margin = new Padding(16, 6, 4, 0) }, cbItem,
            });

            GrillaHelper.ConfigurarListado(dgvEstado);
            GrillaHelper.Columna(dgvEstado, nameof(EstadoCampoDTO.Campo), "Campo", 90);
            GrillaHelper.Columna(dgvEstado, nameof(EstadoCampoDTO.Original), "Estado original", 170);
            GrillaHelper.Columna(dgvEstado, nameof(EstadoCampoDTO.Actual), "Estado actual", 170);
            GrillaHelper.Columna(dgvEstado, nameof(EstadoCampoDTO.Cambios), "Cambios", 50, derecha: true);
            dgvEstado.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.CellStyle != null && dgvEstado.Rows[e.RowIndex].DataBoundItem is EstadoCampoDTO { Modificado: true })
                    e.CellStyle.Font = fuenteModificado ??= new Font(dgvEstado.Font, FontStyle.Bold);
            };

            GrillaHelper.ConfigurarListado(dgvHistorial);
            GrillaHelper.Columna(dgvHistorial, nameof(CambioAuditoriaDTO.Fecha), "Fecha", 100, "dd/MM/yyyy HH:mm:ss");
            GrillaHelper.Columna(dgvHistorial, nameof(CambioAuditoriaDTO.Usuario), "Usuario", 70);
            GrillaHelper.Columna(dgvHistorial, nameof(CambioAuditoriaDTO.Operacion), "Operación", 110);
            GrillaHelper.Columna(dgvHistorial, nameof(CambioAuditoriaDTO.Campo), "Campo", 105);
            GrillaHelper.Columna(dgvHistorial, nameof(CambioAuditoriaDTO.ValorAnterior), "Valor anterior", 140);
            GrillaHelper.Columna(dgvHistorial, nameof(CambioAuditoriaDTO.ValorNuevo), "Valor nuevo", 140);
            AgregarColumnas(dgvHistorial);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 300 };
            split.Panel1.Controls.Add(dgvEstado);
            split.Panel1.Controls.Add(new Label { Text = "Estado original y actual", Dock = DockStyle.Top, Height = 24, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold) });
            split.Panel2.Controls.Add(dgvHistorial);
            split.Panel2.Controls.Add(new Label { Text = "Transformaciones (de la más reciente a la más antigua)", Dock = DockStyle.Top, Height = 24, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold) });

            var botones = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 6, 8, 6), FlowDirection = FlowDirection.RightToLeft };
            botones.Controls.AddRange(new Control[] { btnCerrar, btnImprimir });

            Controls.Add(split);
            Controls.Add(lblAclaracion);
            Controls.Add(lblTitulo);
            Controls.Add(busqueda);
            Controls.Add(botones);
        }

        private async Task BuscarYMostrarAsync(TItem? seleccionar)
        {
            try
            {
                var items = await BuscarAsync(txtBuscar.Text, cts.Token);
                var elegido = seleccionar == null ? null : items.FirstOrDefault(i => EsElMismo(i, seleccionar));
                if (seleccionar != null && elegido == null) items.Insert(0, elegido = seleccionar);
                cbItem.DataSource = items;
                if (elegido != null) cbItem.SelectedItem = elegido;
                if (items.Count == 0)
                {
                    pedido++;   // si todavía cargaba otro, que no aparezca
                    lblTitulo.Text = "No se encontraron resultados.";
                    lblAclaracion.Text = "";
                    dgvEstado.DataSource = null; dgvHistorial.DataSource = null;
                }
            }
            catch (Exception c) when (ManejadorErrores.EsCancelacion(c, cts.Token)) { }
            catch (Exception ex) { ManejadorErrores.Mostrar(this, ex, "No se pudo buscar."); }
        }

        private async Task MostrarAsync(TItem item)
        {
            int propio = ++pedido;
            UseWaitCursor = true;
            try
            {
                var t = await CargarAsync(item, cts.Token);
                if (propio != pedido) return;
                if (t == null)
                {
                    lblTitulo.Text = $"{char.ToUpper(entidad[0])}{entidad[1..]} ya no existe.";
                    lblAclaracion.Text = "";
                    dgvEstado.DataSource = null; dgvHistorial.DataSource = null;
                    return;
                }
                lblTitulo.Text = t.Titulo;
                lblAclaracion.Text = (t.AltaRegistrada
                        ? "Estado original: valores registrados en el alta."
                        : $"Estado original reconstruido: {entidad} se cargó antes de activar la auditoría; se toma el valor anterior al primer cambio de cada campo.")
                    + (t.Historial.Count == 1 ? " · 1 transformación." : $" · {t.Historial.Count} transformaciones.");
                dgvEstado.DataSource = t.Estado;
                dgvHistorial.DataSource = t.Historial;
            }
            catch (Exception c) when (ManejadorErrores.EsCancelacion(c, cts.Token)) { }
            catch (Exception ex) { ManejadorErrores.Mostrar(this, ex, "No se pudo cargar el historial."); }
            finally { if (propio == pedido) UseWaitCursor = false; }
        }
    }
}
