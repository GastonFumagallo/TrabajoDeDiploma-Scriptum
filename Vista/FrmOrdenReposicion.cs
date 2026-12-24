using Vista.Comun;
using Controladora;
using Modelo;
using Modelo.EstadosOrden;
using Servicios;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Vista.Inventario;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Orden de reposición (compra a proveedor): cabecera con número, fecha, proveedor y contacto,
    /// solicitante y estado; ítems con cantidad y costo editables; total y observaciones.
    ///
    /// Flujo: Pendiente (borrador editable) → Emitir (email al proveedor) → Solicitada → Registrar recepción → Recibida
    /// (o Recibida parcialmente, y se registra cada entrega que falte). Qué se puede hacer lo dice el estado de la orden.
    /// La recepción es un modo de la misma pantalla: se cargan cantidad y costo realmente recibidos y
    /// <see cref="OrdenReposicionService.RecibirAsync"/> impacta stock, costos e historial en una transacción.
    /// </summary>
    public partial class FrmOrdenReposicion : Form
    {
        /// <summary>Ítem de la lista de sugerencias.</summary>
        private sealed record Sugerencia(ProductoInventarioDTO Libro, decimal Costo)
        {
            public override string ToString() =>
                $"{Libro.Titulo} — {Libro.Autor}   |   stock {Libro.Stock} (mín. {Libro.StockMinimo})   |   " +
                $"sugerido {Math.Max(1, Libro.CantidadSugerida)}   |   costo ${Costo:N2}";
        }

        private readonly int? ordenIdInicial;
        private readonly int? proveedorInicial;
        private readonly IReadOnlyList<int>? libroIdsIniciales;
        private readonly bool iniciarRecepcion;

        private readonly BindingList<ItemOrdenDTO> items = new();
        private readonly System.Windows.Forms.Timer timerBusqueda = new() { Interval = 150 };
        private readonly CancellationTokenSource cts = new();

        private List<ProductoInventarioDTO> catalogo = new();
        private List<ProveedorContactoDTO> proveedores = new();
        private Dictionary<int, decimal> preciosProveedor = new();
        private ProductoInventarioDTO? libroSeleccionado;

        private string estado = EstadoOrden.Pendiente;
        private bool modoRecepcion;
        private bool modificado;
        private bool ocupado;
        private int version;
        private decimal montoRecibido;   // de las entregas vigentes
        private bool tieneRecepciones;   // también si están todas anuladas
        private bool cerradaConFaltante;
        private OrdenReposicionDetalleDTO? guardada;   // lo último que se leyó de la base
        private readonly ToolTip ayuda = new();
        private readonly ContextMenuStrip menuCorreo = new();
        private readonly ToolStripMenuItem miReenviar = new(), miReclamar = new("Reclamar lo pendiente");
        private bool cargando = true;

        /// <summary>Id de la orden (null mientras es una orden nueva sin guardar). Lo usa el inventario para re-seleccionarla.</summary>
        public int? OrdenId { get; private set; }

        /// <summary>Orden nueva y vacía.</summary>
        public FrmOrdenReposicion() : this(null, null, null, false) { }

        /// <summary>Orden nueva precargada con libros (desde Inventario), con cantidades sugeridas hasta el stock óptimo.</summary>
        public FrmOrdenReposicion(int? proveedorId, IReadOnlyList<int> libroIds) : this(null, proveedorId, libroIds, false) { }

        /// <summary>Abre una orden existente; con <paramref name="iniciarRecepcion"/> entra directo a cargar lo recibido.</summary>
        public FrmOrdenReposicion(int ordenId, bool iniciarRecepcion) : this(ordenId, null, null, iniciarRecepcion) { }

        private FrmOrdenReposicion(int? ordenId, int? proveedorId, IReadOnlyList<int>? libroIds, bool iniciarRecepcion)
        {
            InitializeComponent();
            // "Solicitante" va siempre a continuación de la fecha (que cambia de largo según incluya la hora).
            lblFecha.SizeChanged += (_, _) => lblUsuario.Left = lblFecha.Right + 16;
            ordenIdInicial = ordenId;
            proveedorInicial = proveedorId;
            libroIdsIniciales = libroIds;
            this.iniciarRecepcion = iniciarRecepcion;

            ConfigurarGrilla();
            ConfigurarBusqueda();
            ConfigurarCabeceraYPie();

            FormClosing += FrmOrdenReposicion_FormClosing;
            Disposed += (_, _) => { timerBusqueda.Dispose(); cts.Dispose(); };
        }

        /// <summary>Color de las órdenes recibidas en parte, acá y en el listado.</summary>
        internal static readonly Color ColorParcial = Color.FromArgb(15, 118, 110);

        private static string Usuario => PermisoService.Instancia.UsuarioActual?.USU_Nombre ?? "desconocido";
        private static bool PuedeGenerar => PermisoService.Instancia.TienePermiso(OrdenReposicionService.PermisoGenerar);

        private EstadoOrdenBase Estado => EstadosOrdenFactory.Obtener(estado);
        private bool Editable => Estado.PuedeEditar && !modoRecepcion && PuedeGenerar;

        #region Carga

        private async void FrmOrdenReposicion_Load(object sender, EventArgs e)
        {
            try
            {
                UseWaitCursor = true;
                Enabled = false;

                var proveedoresTask = OrdenReposicionService.Instancia.ObtenerProveedoresAsync(incluirInactivos: true, cts.Token);
                var catalogoTask = InventarioService.Instancia.ObtenerInventarioAsync(new FiltroInventario(), ordenIdInicial, cts.Token);
                await Task.WhenAll(proveedoresTask, catalogoTask);
                proveedores = proveedoresTask.Result;
                catalogo = catalogoTask.Result;
                cbProveedor.DataSource = proveedores;

                if (ordenIdInicial is int id)
                {
                    await CargarOrdenAsync(id);
                }
                else
                {
                    OrdenId = null;
                    estado = EstadoOrden.Pendiente;
                    lblFecha.Text = $"Fecha de emisión: {DateTime.Now:dd/MM/yyyy}";
                    lblUsuario.Text = $"Solicitante: {Usuario}";
                    cbProveedor.SelectedItem = proveedores.FirstOrDefault(p => p.ProveedorId == proveedorInicial);
                    if (cbProveedor.SelectedItem == null) cbProveedor.SelectedIndex = -1;
                    await CargarPreciosProveedorAsync();

                    if (libroIdsIniciales is { Count: > 0 })
                    {
                        var sugeridos = await OrdenReposicionService.Instancia.SugerirItemsAsync(
                            libroIdsIniciales, ProveedorSeleccionado?.ProveedorId, ct: cts.Token);
                        foreach (var item in sugeridos) items.Add(item);
                        modificado = items.Count > 0;
                    }
                }
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { return; }
            catch (Exception ex)
            {
                MostrarError("No se pudo cargar la orden.", ex);
            }
            finally
            {
                Enabled = true;
                UseWaitCursor = false;
                cargando = false;
            }

            ActualizarContacto();
            AplicarModo();
            if (iniciarRecepcion && Estado.PuedeRecibir)
                await RecibirAsync();
            else if (Editable)
                txtBuscar.Focus();
        }

        private async Task CargarOrdenAsync(int ordenId)
        {
            var orden = await OrdenReposicionService.Instancia.ObtenerOrdenAsync(ordenId, cts.Token);
            if (orden == null)
            {
                MessageBox.Show("La orden ya no existe.", "Orden de reposición", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
                return;
            }

            OrdenId = orden.OrdenId;
            guardada = orden;
            estado = orden.EstadoCodigo;
            version = orden.Version;
            montoRecibido = orden.MontoRecibido;
            tieneRecepciones = orden.TieneRecepciones;
            cerradaConFaltante = orden.MotivoCierre != null;
            modoRecepcion = false;
            cargando = true;
            cbProveedor.SelectedItem = proveedores.FirstOrDefault(p => p.ProveedorId == orden.ProveedorId);
            cargando = false;
            txtObservaciones.Text = orden.Observaciones;
            lblFecha.Text = $"Fecha de emisión: {orden.Fecha:dd/MM/yyyy HH:mm}";
            lblUsuario.Text = $"Solicitante: {orden.Usuario ?? "—"}";
            lblInfoEstado.Text = orden.EstadoCodigo switch
            {
                EstadoOrden.Recibida => $"Recibida el {orden.FechaRecepcion:dd/MM/yyyy HH:mm} por {orden.UsuarioRecepcion}." +
                                        (orden.MotivoCierre == null ? "" : $"\nCerrada con faltante: {orden.MotivoCierre}"),
                EstadoOrden.RecibidaParcial => $"Última entrega el {orden.FechaRecepcion:dd/MM/yyyy HH:mm}, por {orden.UsuarioRecepcion}. " +
                                               $"Faltan {orden.Items.Sum(i => i.Pendiente)} unidad(es).\n{UltimoCorreo(orden)}",
                EstadoOrden.Cancelada => $"Cancelada: {orden.MotivoCancelacion}",
                EstadoOrden.Solicitada => UltimoCorreo(orden),
                _ => string.Empty,
            };

            items.RaiseListChangedEvents = false;
            items.Clear();
            foreach (var item in orden.Items) items.Add(item);
            items.RaiseListChangedEvents = true;
            items.ResetBindings();

            await CargarPreciosProveedorAsync();
            modificado = false;
        }

        private static string UltimoCorreo(OrdenReposicionDetalleDTO orden) => orden.UltimoEnvio is { } envio
            ? $"Último correo: {envio.TipoTexto.ToLower()}, {envio.Fecha:dd/MM/yyyy HH:mm} ({envio.Usuario ?? "—"})."
            : "Sin envío de correo registrado.";

        private async Task CargarPreciosProveedorAsync()
        {
            preciosProveedor = ProveedorSeleccionado is ProveedorContactoDTO p
                ? await OrdenReposicionService.Instancia.ObtenerPreciosProveedorAsync(p.ProveedorId, catalogo.Select(l => l.LibroId), cts.Token)
                : new();
        }

        #endregion

        #region Cabecera, modo y totales

        private ProveedorContactoDTO? ProveedorSeleccionado => cbProveedor.SelectedItem as ProveedorContactoDTO;

        private void ConfigurarCabeceraYPie()
        {
            cbProveedor.SelectionChangeCommitted += async (_, _) => await CambiarProveedorAsync();
            txtObservaciones.TextChanged += (_, _) => { if (!cargando && Editable) modificado = true; };
            chkSoloProveedor.CheckedChanged += (_, _) => MostrarSugerencias();

            btnGuardar.Click += async (_, _) => await GuardarAsync(mostrarMensaje: true);
            lnkEntrega.LinkClicked += async (_, _) => await CambiarFechaAsync();
            Disposed += (_, _) => { ayuda.Dispose(); menuCorreo.Dispose(); };
            btnPdf.Click += async (_, _) => await GuardarPdfAsync();
            btnEnvios.Click += async (_, _) => await VerEnviosAsync();
            btnCorreo.Click += (_, _) => menuCorreo.Show(btnCorreo, new Point(0, btnCorreo.Height));
            miReenviar.Click += async (_, _) => await EnviarCorreoAsync(TipoEnvioOrden.Pedido);
            miReclamar.Click += async (_, _) => await EnviarCorreoAsync(TipoEnvioOrden.Reclamo);
            menuCorreo.Items.AddRange([miReenviar, miReclamar]);
            btnEmitir.Click += async (_, _) => await EmitirAsync();
            btnRecibir.Click += async (_, _) => await RecibirAsync();
            btnRecepciones.Click += async (_, _) => await VerRecepcionesAsync();
            btnCerrarFaltante.Click += async (_, _) => await CerrarConFaltanteAsync();
            btnCerrar.Click += (_, _) => Close();
        }

        private void ActualizarContacto()
        {
            var p = ProveedorSeleccionado;
            lblContacto.Text = p == null
                ? "Seleccione el proveedor al que se le hace el pedido."
                : $"Contacto: {p.Contacto}   ·   Tel.: {(string.IsNullOrWhiteSpace(p.Telefono) ? "—" : p.Telefono)}   ·   " +
                  $"Email: {(string.IsNullOrWhiteSpace(p.Email) ? "— (no se podrá enviar por correo)" : p.Email)}";
        }

        private async Task CambiarProveedorAsync()
        {
            if (cargando) return;
            ActualizarContacto();
            modificado = true;

            try
            {
                await CargarPreciosProveedorAsync();
            }
            catch (Exception ex)
            {
                MostrarError("No se pudieron cargar los precios del proveedor.", ex);
                return;
            }

            // Ofrece actualizar los costos de los ítems ya cargados con los precios pactados con el nuevo proveedor.
            var conPrecio = items.Where(i => preciosProveedor.ContainsKey(i.LibroId) && preciosProveedor[i.LibroId] != i.CostoUnitario).ToList();
            if (conPrecio.Count > 0 &&
                MessageBox.Show($"El proveedor tiene precio pactado para {conPrecio.Count} ítem(s) de la orden.\n¿Actualizar sus costos?",
                    "Cambio de proveedor", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                foreach (var item in conPrecio) item.CostoUnitario = preciosProveedor[item.LibroId];
                items.ResetBindings();
            }
            Recalcular();
        }

        /// <summary>Habilita/oculta controles según el estado de la orden y si se está registrando la recepción.</summary>
        private void AplicarModo()
        {
            bool editable = Editable;
            bool hayEntregas = items.Any(i => i.YaRecibida > 0);

            lblNumero.Text = OrdenId is int id
                ? $"Orden {OrdenReposicion.FormatearNumero(id)}"
                : "Nueva orden de reposición";
            // El modo va en la línea de estado: en el título no entra sin tapar el combo de proveedor.
            lblEstadoOrden.Text = $"Estado: {Estado.Descripcion}" + (modoRecepcion ? " · Recepción de mercadería" : "");
            lblEstadoOrden.ForeColor = estado switch
            {
                EstadoOrden.Solicitada => ScriptumTheme.Primario,
                EstadoOrden.RecibidaParcial => ColorParcial,
                EstadoOrden.Recibida => ScriptumTheme.Exito,
                EstadoOrden.Cancelada => ScriptumTheme.TextoSuave,
                _ => ScriptumTheme.Advertencia,
            };

            cbProveedor.Enabled = editable;
            panelCarga.Visible = editable;
            txtObservaciones.ReadOnly = !editable;

            colQuitar.Visible = editable;
            colCantidad.ReadOnly = colCosto.ReadOnly = !editable;
            colCantidad.HeaderText = editable ? "A pedir" : "Pedido";
            colYaRecibido.Visible = colPendiente.Visible = modoRecepcion || hayEntregas;
            colRecibido.Visible = colCostoRecibido.Visible = modoRecepcion;
            colRecibido.ReadOnly = colCostoRecibido.ReadOnly = !modoRecepcion;
            // Al recibir importa lo que llega: se dejan sólo las columnas que ayudan a controlarlo.
            colLibroId.Visible = colStock.Visible = colOptimo.Visible = colSubtotal.Visible = !modoRecepcion;
            chkActualizarCostos.Visible = lblRemito.Visible = txtRemito.Visible = modoRecepcion;

            var permisos = PermisoService.Instancia;
            btnGuardar.Visible = editable;
            btnEmitir.Visible = editable && Estado.PuedeEmitir;
            btnRecibir.Visible = Estado.PuedeRecibir && permisos.TienePermiso(OrdenReposicionService.PermisoRecibir);
            btnRecibir.Text = modoRecepcion ? "Confirmar recepción" : "Registrar recepción";
            btnRecepciones.Visible = tieneRecepciones;
            btnCerrarFaltante.Visible = Estado.PuedeCerrarConFaltante && !modoRecepcion && permisos.TienePermiso(OrdenReposicionService.PermisoCancelar);
            btnCerrar.Text = modoRecepcion ? "Cancelar" : "Cerrar";

            MostrarEntrega();
            // Lo que va al proveedor se arma con lo guardado; mientras se carga una entrega no tiene lugar.
            btnPdf.Visible = !modoRecepcion && (OrdenId != null || editable);
            btnCorreo.Visible = !modoRecepcion && PuedeGenerar && EstadoOrden.EnEspera.Contains(estado);
            btnEnvios.Visible = !modoRecepcion && guardada?.UltimoEnvio != null;
            miReenviar.Text = guardada?.PedidoEnviado == true ? "Reenviar el pedido" : "Enviar el pedido";
            miReclamar.Enabled = guardada?.DiasAtraso > 0;
            miReclamar.Text = miReclamar.Enabled ? "Reclamar lo pendiente" : "Reclamar lo pendiente (no está atrasada)";

            if (modoRecepcion)
                lblInfoEstado.Text = "Cargue lo que llegó en esta entrega. Si todavía falta algo, la orden queda abierta.";

            dgvItems.Invalidate();
            Recalcular();
        }

        /// <summary>Línea con la fecha prometida, el atraso y el enlace para cambiarla.</summary>
        private void MostrarEntrega()
        {
            // Una orden recibida o cancelada sin fecha no tiene nada que mostrar; un borrador la define al emitirse.
            bool mostrar = !modoRecepcion && guardada != null && (Estado.PuedeCambiarFecha || guardada.FechaPrometida != null);
            lnkEntrega.Visible = mostrar;
            if (guardada == null || !mostrar) return;

            int atraso = guardada.DiasAtraso;
            string texto = guardada.FechaPrometida is DateTime fecha
                ? $"Entrega prometida: {fecha:dd/MM/yyyy}" + (atraso > 0 ? $" · {DiasDeAtraso(atraso)}" : "") +
                  (guardada.FechaPrometidaOriginal != fecha ? $" · la original era {guardada.FechaPrometidaOriginal:dd/MM/yyyy}" : "")
                : "Entrega prometida: sin fecha";
            string enlace = Estado.PuedeCambiarFecha && PermisoService.Instancia.TienePermiso(OrdenReposicionService.PermisoGenerar)
                ? guardada.FechaPrometida == null ? "Cargar fecha" : "Cambiar fecha"
                : string.Empty;

            lnkEntrega.LinkArea = new LinkArea(0, 0);   // el área vieja puede no entrar en el texto nuevo
            lnkEntrega.Text = enlace == string.Empty ? texto : $"{texto}   {enlace}";
            lnkEntrega.LinkArea = enlace == string.Empty ? new LinkArea(0, 0) : new LinkArea(texto.Length + 3, enlace.Length);
            lnkEntrega.ForeColor = atraso > 0 ? ScriptumTheme.Error : lblFecha.ForeColor;
            ayuda.SetToolTip(lnkEntrega, guardada.MotivoCambioFecha == null ? null
                : $"Último cambio, por {guardada.UsuarioCambioFecha}: {guardada.MotivoCambioFecha}");
        }

        internal static string DiasDeAtraso(int dias) => dias == 1 ? "1 día de atraso" : $"{dias} días de atraso";

        private void Recalcular()
        {
            if (modoRecepcion)
            {
                lblTotalTitulo.Text = $"Esta entrega ({items.Sum(i => i.CantidadARecibir ?? 0)} u.)";
                lblTotal.Text = $"${items.Sum(i => (i.CantidadARecibir ?? 0) * (i.CostoARecibir ?? i.CostoEsperado)):N2}";
            }
            else if (items.Any(i => i.YaRecibida > 0))
            {
                lblTotalTitulo.Text = $"Total recibido ({items.Sum(i => i.YaRecibida)} u.)";
                lblTotal.Text = $"${montoRecibido:N2}";
            }
            else
            {
                lblTotalTitulo.Text = $"Total estimado ({items.Sum(i => i.CantidadPedida)} u.)";
                lblTotal.Text = $"${items.Sum(i => i.Subtotal):N2}";
            }
        }

        #endregion

        #region Ítems (grilla)

        private void ConfigurarGrilla()
        {
            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(dgvItems, true);
            dgvItems.AutoGenerateColumns = false;
            dgvItems.DataSource = items;
            dgvItems.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

            foreach (var col in new DataGridViewColumn[] { colCosto, colSubtotal, colCostoRecibido })
                col.DefaultCellStyle.Format = "N2";
            foreach (var col in new DataGridViewColumn[] { colStock, colOptimo, colCantidad, colCosto, colSubtotal, colYaRecibido, colPendiente, colRecibido, colCostoRecibido })
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            dgvItems.CellValidating += dgvItems_CellValidating;
            dgvItems.CellEndEdit += (_, e) =>
            {
                GrillaHelper.LimpiarErrorCelda(dgvItems, e.RowIndex, e.ColumnIndex);
                items.ResetItem(e.RowIndex);
                if (Editable) modificado = true;
                Recalcular();
            };
            dgvItems.DataError += (_, e) => e.Cancel = true;
            dgvItems.CellContentClick += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == colQuitar.Index && Editable && !ocupado)
                    QuitarItem(e.RowIndex);
            };
            dgvItems.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Delete && Editable && !dgvItems.IsCurrentCellInEditMode && dgvItems.CurrentRow != null)
                {
                    QuitarItem(dgvItems.CurrentRow.Index);
                    e.Handled = true;
                }
            };

            // Resalta las celdas editables y, en recepción, las diferencias contra lo que falta.
            dgvItems.CellFormatting += (_, e) =>
            {
                if (e.RowIndex < 0 || e.CellStyle == null || dgvItems.Rows[e.RowIndex].DataBoundItem is not ItemOrdenDTO item) return;
                var columna = dgvItems.Columns[e.ColumnIndex];
                bool editableCelda = !columna.ReadOnly && columna != colQuitar && !dgvItems.ReadOnly;
                if (editableCelda)
                    e.CellStyle.BackColor = Color.FromArgb(255, 252, 225);
                if (columna == colRecibido && item.CantidadARecibir is int llega && llega != item.Pendiente)
                    e.CellStyle.ForeColor = Color.Firebrick;
                if (columna == colPendiente && !Estado.EsActiva)
                {
                    e.Value = "—";   // la orden terminó: ya no se espera nada
                    e.FormattingApplied = true;
                }
            };
        }

        private void QuitarItem(int indice)
        {
            if (indice < 0 || indice >= items.Count) return;
            items.RemoveAt(indice);
            modificado = true;
            Recalcular();
        }

        private void dgvItems_CellValidating(object? sender, DataGridViewCellValidatingEventArgs e)
        {
            var columna = dgvItems.Columns[e.ColumnIndex];
            if (columna.ReadOnly) return;
            string texto = Convert.ToString(e.FormattedValue) ?? string.Empty;
            string? error = null;

            if (columna == colCantidad)
                error = int.TryParse(texto, out int n) && n > 0 ? null : "La cantidad debe ser un entero mayor a 0.";
            else if (columna == colRecibido)
                error = int.TryParse(texto, out int n) && n >= 0 ? null : "La cantidad recibida debe ser un entero mayor o igual a 0.";
            else if (columna == colCosto || columna == colCostoRecibido)
                error = decimal.TryParse(texto, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal d) && d >= 0
                    ? null : "El costo debe ser un número mayor o igual a 0.";

            if (error != null)
            {
                GrillaHelper.MostrarErrorCelda(dgvItems, e.RowIndex, e.ColumnIndex, error);
                e.Cancel = true;
            }
        }

        #endregion

        #region Búsqueda y carga de libros

        private void ConfigurarBusqueda()
        {
            timerBusqueda.Tick += (_, _) => { timerBusqueda.Stop(); MostrarSugerencias(); };
            txtBuscar.TextChanged += (_, _) => { timerBusqueda.Stop(); timerBusqueda.Start(); };
            txtBuscar.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ResolverBusqueda();
                }
                else if (e.KeyCode == Keys.Down && lstSugerencias.Visible)
                {
                    e.SuppressKeyPress = true;
                    lstSugerencias.Focus();
                    lstSugerencias.SelectedIndex = Math.Max(0, lstSugerencias.SelectedIndex);
                }
                else if (e.KeyCode == Keys.Escape && lstSugerencias.Visible)
                {
                    e.SuppressKeyPress = true;
                    lstSugerencias.Visible = false;
                }
            };
            txtBuscar.Leave += (_, _) => BeginInvoke(() => { if (!lstSugerencias.Focused) lstSugerencias.Visible = false; });

            lstSugerencias.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ElegirSugerencia(); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; lstSugerencias.Visible = false; txtBuscar.Focus(); }
                else if (e.KeyCode == Keys.Up && lstSugerencias.SelectedIndex <= 0) { e.SuppressKeyPress = true; txtBuscar.Focus(); }
            };
            lstSugerencias.MouseClick += (_, _) => ElegirSugerencia();
            lstSugerencias.Leave += (_, _) => BeginInvoke(() => { if (!txtBuscar.Focused) lstSugerencias.Visible = false; });

            numCantidad.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; numCosto.Focus(); numCosto.Select(0, numCosto.Text.Length); } };
            numCosto.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AgregarSeleccionado(); } };
            btnAgregar.Click += (_, _) => AgregarSeleccionado();
        }

        private decimal CostoSugerido(ProductoInventarioDTO libro) =>
            preciosProveedor.TryGetValue(libro.LibroId, out var precio) ? precio : libro.PrecioCosto;

        private IEnumerable<ProductoInventarioDTO> Buscar(string texto)
        {
            var isbn = Libro.NormalizarISBN(texto);
            return catalogo
                .Where(l => !chkSoloProveedor.Checked || preciosProveedor.ContainsKey(l.LibroId))
                .Where(l => Contiene(l.Titulo) || Contiene(l.Autor) || (isbn != null && (l.Codigo?.Contains(isbn) ?? false)))
                .OrderBy(l => l.Estado == EstadoStock.Normal)   // primero los que necesitan reposición
                .ThenBy(l => l.Titulo);

            bool Contiene(string? campo) => campo?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false;
        }

        private void MostrarSugerencias()
        {
            string texto = txtBuscar.Text.Trim();
            if (texto.Length < 2) { lstSugerencias.Visible = false; return; }

            var sugerencias = Buscar(texto).Take(30).Select(l => new Sugerencia(l, CostoSugerido(l))).ToArray();
            if (sugerencias.Length == 0) { lstSugerencias.Visible = false; return; }

            lstSugerencias.BeginUpdate();
            lstSugerencias.Items.Clear();
            lstSugerencias.Items.AddRange(sugerencias);
            lstSugerencias.EndUpdate();

            var origen = PointToClient(txtBuscar.Parent!.PointToScreen(txtBuscar.Location));
            lstSugerencias.Location = new Point(origen.X, origen.Y + txtBuscar.Height + 2);
            lstSugerencias.Width = 900;
            lstSugerencias.Height = Math.Min(240, lstSugerencias.ItemHeight * sugerencias.Length + 6);
            lstSugerencias.Visible = true;
            lstSugerencias.BringToFront();
        }

        /// <summary>Enter en el buscador: ISBN exacto o resultado único se selecciona directo; si no, se muestran opciones.</summary>
        private void ResolverBusqueda()
        {
            string texto = txtBuscar.Text.Trim();
            if (texto.Length == 0) return;

            if (lstSugerencias.Visible && lstSugerencias.SelectedItem is Sugerencia elegida)
            {
                SeleccionarLibro(elegida.Libro);
                return;
            }

            var isbn = Libro.NormalizarISBN(texto);
            var exacto = isbn is { Length: >= 8 } ? catalogo.FirstOrDefault(l => Libro.NormalizarISBN(l.Codigo) == isbn) : null;
            var coincidencias = exacto != null ? new List<ProductoInventarioDTO> { exacto } : Buscar(texto).Take(2).ToList();

            if (coincidencias.Count == 1)
                SeleccionarLibro(coincidencias[0]);
            else if (coincidencias.Count == 0)
                lblSeleccion.Text = $"No se encontró ningún libro para \"{texto}\".";
            else
            {
                MostrarSugerencias();
                lstSugerencias.Focus();
                lstSugerencias.SelectedIndex = 0;
            }
        }

        private void ElegirSugerencia()
        {
            if (lstSugerencias.SelectedItem is Sugerencia s)
                SeleccionarLibro(s.Libro);
        }

        private void SeleccionarLibro(ProductoInventarioDTO libro)
        {
            lstSugerencias.Visible = false;
            libroSeleccionado = libro;
            numCantidad.Value = Math.Clamp(Math.Max(1, libro.CantidadSugerida), numCantidad.Minimum, numCantidad.Maximum);
            numCosto.Value = Math.Clamp(CostoSugerido(libro), numCosto.Minimum, numCosto.Maximum);

            string yaEnOrden = items.Any(i => i.LibroId == libro.LibroId) ? "   ·   ya está en esta orden (se sumará)" : "";
            string enPedido = libro.EnPedido > 0 ? $"   ·   {libro.EnPedido} u. ya pedidas en otras órdenes" : "";
            lblSeleccion.Text = $"{libro.Titulo}   ·   stock {libro.Stock} / mínimo {libro.StockMinimo} / óptimo {libro.StockOptimo}{enPedido}{yaEnOrden}";

            numCantidad.Focus();
            numCantidad.Select(0, numCantidad.Text.Length);
        }

        private void AgregarSeleccionado()
        {
            if (!Editable || libroSeleccionado is not ProductoInventarioDTO libro)
            {
                lblSeleccion.Text = "Busque y seleccione un libro primero.";
                txtBuscar.Focus();
                return;
            }

            var existente = items.FirstOrDefault(i => i.LibroId == libro.LibroId);
            if (existente != null)
            {
                existente.CantidadPedida += (int)numCantidad.Value;
                existente.CostoUnitario = numCosto.Value;
                items.ResetItem(items.IndexOf(existente));
            }
            else
            {
                items.Add(new ItemOrdenDTO
                {
                    LibroId = libro.LibroId,
                    Codigo = libro.Codigo,
                    Titulo = libro.Titulo,
                    StockActual = libro.Stock,
                    StockOptimo = libro.StockOptimo,
                    CantidadPedida = (int)numCantidad.Value,
                    CostoUnitario = numCosto.Value,
                });
            }

            modificado = true;
            libroSeleccionado = null;
            lblSeleccion.Text = $"Agregado: {(int)numCantidad.Value} × {libro.Titulo}";
            txtBuscar.Clear();
            txtBuscar.Focus();
            Recalcular();
        }

        #endregion

        #region Guardar, emitir, recibir

        private bool ValidarOrden()
        {
            if (dgvItems.IsCurrentCellInEditMode && !dgvItems.EndEdit()) return false;
            if (ProveedorSeleccionado == null)
            {
                MessageBox.Show("Seleccione un proveedor.", "Orden incompleta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cbProveedor.Focus();
                return false;
            }
            if (items.Count == 0)
            {
                MessageBox.Show("Agregue al menos un libro a la orden.", "Orden incompleta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtBuscar.Focus();
                return false;
            }
            return true;
        }

        private async Task<bool> GuardarAsync(bool mostrarMensaje)
        {
            if (ocupado || !Editable || !ValidarOrden()) return false;

            var solicitud = new GuardarOrdenSolicitud
            {
                OrdenId = OrdenId,
                Version = version,
                ProveedorId = ProveedorSeleccionado!.ProveedorId,
                Observaciones = txtObservaciones.Text,
                Items = items.Select(i => (i.LibroId, i.CantidadPedida, i.CostoUnitario)).ToList(),
            };

            bool ok = false;
            await EjecutarAsync(async () =>
            {
                var r = await OrdenReposicionService.Instancia.GuardarAsync(solicitud, cts.Token);
                if (!r.Exito)
                {
                    MessageBox.Show(r.Mensaje, "No se pudo guardar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await RecargarSiCambioAsync(r);
                    return;
                }
                OrdenId = r.Id;   // aunque falle la recarga, volver a guardar no tiene que crear otra orden
                if (!await RecargarAsync(r.Id, "La orden se guardó.")) return;
                ok = true;
                if (mostrarMensaje)
                    MessageBox.Show($"Orden {OrdenReposicion.FormatearNumero(r.Id)} guardada como borrador.", "Orden guardada",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
            }, "No se pudo guardar la orden.");
            return ok;
        }

        private async Task EmitirAsync()
        {
            if (ocupado || !Editable) return;
            if ((modificado || OrdenId == null) && !await GuardarAsync(mostrarMensaje: false)) return;
            if (OrdenId is not int ordenId) return;

            var proveedor = ProveedorSeleccionado!;
            if (DlgFechaOrden.Emitir(this, OrdenReposicion.FormatearNumero(ordenId), proveedor) is not var (enviarEmail, fechaPrometida)) return;

            await EjecutarAsync(async () =>
            {
                var r = await OrdenReposicionService.Instancia.EmitirAsync(ordenId, version, enviarEmail, fechaPrometida, cts.Token);
                if (!await RecargarAsync(ordenId, r.Mensaje)) return;   // también trae la versión nueva, por si se marca igual

                if (!r.Exito && !r.Desactualizada && enviarEmail && Editable &&
                    MessageBox.Show($"{r.Mensaje}\n\nLa orden sigue pendiente. ¿Marcarla como solicitada igual?",
                        "Emitir orden", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    r = await OrdenReposicionService.Instancia.EmitirAsync(ordenId, version, enviarEmail: false, fechaPrometida, cts.Token);
                    if (!await RecargarAsync(ordenId, r.Mensaje)) return;
                }
                else if (!r.Exito && (r.Desactualizada || !enviarEmail || !Editable))
                {
                    MessageBox.Show(r.Mensaje, "Emitir orden", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                if (r.Exito)
                    MessageBox.Show(r.Mensaje, "Orden emitida", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }, "No se pudo emitir la orden.");
        }

        private async Task CambiarFechaAsync()
        {
            if (ocupado || modoRecepcion || !Estado.PuedeCambiarFecha || guardada is not { } orden) return;
            if (DlgFechaOrden.Cambiar(this, orden) is not var (fecha, motivo)) return;

            await EjecutarAsync(async () =>
            {
                var r = await OrdenReposicionService.Instancia.CambiarFechaPrometidaAsync(orden.OrdenId, version, fecha, motivo, cts.Token);
                if (!r.Exito) MessageBox.Show(r.Mensaje, "Fecha prometida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                await RecargarAsync(orden.OrdenId, r.Mensaje);
            }, "No se pudo cambiar la fecha prometida.");
        }

        /// <summary>Guarda el pedido en PDF. Sale de la base: si hay cambios sin guardar, primero los guarda.</summary>
        private async Task GuardarPdfAsync()
        {
            if (ocupado || modoRecepcion) return;
            if (Editable && (modificado || OrdenId == null))
            {
                if (MessageBox.Show("Hay cambios sin guardar. Se guardará la orden antes de crear el PDF. ¿Continuar?",
                        "Guardar PDF", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                if (!await GuardarAsync(mostrarMensaje: false)) return;
            }
            if (OrdenId is not int ordenId) return;

            using var dialogo = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = $"{OrdenReposicion.FormatearNumero(ordenId)}.pdf" };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;

            await EjecutarAsync(async () =>
            {
                if (await OrdenReposicionService.Instancia.GenerarPdfAsync(ordenId, cts.Token) is not var (_, contenido))
                {
                    MessageBox.Show("La orden ya no existe.", "Guardar PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    await File.WriteAllBytesAsync(dialogo.FileName, contenido, cts.Token);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    MessageBox.Show($"No se pudo escribir {dialogo.FileName}.\n\nSi está abierto en otro programa, ciérrelo; si no, elija otra carpeta.",
                        "Guardar PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (MessageBox.Show("El PDF se guardó. ¿Abrirlo?", "Guardar PDF", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialogo.FileName) { UseShellExecute = true });
                }
                catch (Win32Exception)
                {
                    MessageBox.Show("El PDF se guardó, pero Windows no pudo abrirlo.", "Guardar PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }, "No se pudo crear el PDF.");
        }

        private async Task EnviarCorreoAsync(string tipo)
        {
            if (ocupado || modoRecepcion || guardada is not { } orden) return;
            string? email = ProveedorSeleccionado?.Email;
            if (string.IsNullOrWhiteSpace(email))
            {
                MessageBox.Show("El proveedor no tiene un email cargado. Cárguelo en la ficha del proveedor y vuelva a abrir la orden.",
                    "Enviar correo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var (enviar, nota) = DlgEnviarCorreo.Pedir(this, orden, email, tipo);
            if (!enviar) return;

            await EjecutarAsync(async () =>
            {
                var r = await OrdenReposicionService.Instancia.EnviarCorreoAsync(orden.OrdenId, version, tipo, nota, cts.Token);
                MessageBox.Show(r.Mensaje, r.Exito ? "Correo enviado" : "Enviar correo",
                    MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (r.Exito || r.Desactualizada) await RecargarAsync(orden.OrdenId, r.Mensaje);
            }, "No se pudo enviar el correo.");
        }

        private async Task VerEnviosAsync()
        {
            if (OrdenId is not int ordenId) return;
            await EjecutarAsync(async () =>
            {
                var envios = await OrdenReposicionService.Instancia.ObtenerEnviosAsync(ordenId, cts.Token);
                using var dlg = new DlgGrilla($"Correos enviados por {OrdenReposicion.FormatearNumero(ordenId)}",
                    envios.Select(e => new { e.Fecha, Tipo = e.TipoTexto, Usuario = e.Usuario ?? "—", Email = e.Email ?? "—", e.Nota }).ToList(), g =>
                    {
                        g.Columns["Fecha"]!.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm";
                        g.Columns["Email"]!.HeaderText = "Destinatario";
                        foreach (var (columna, ancho) in new[] { ("Fecha", 105), ("Tipo", 60), ("Usuario", 70), ("Email", 175), ("Nota", 200) })
                            g.Columns[columna]!.FillWeight = ancho;
                        g.Columns["Nota"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                        g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
                    }, new Size(1100, 340));
                dlg.ShowDialog(this);
            }, "No se pudieron cargar los envíos.");
        }

        /// <summary>Primer clic: entra en modo recepción. Segundo clic: confirma y registra todo en una transacción.</summary>
        private async Task RecibirAsync()
        {
            if (ocupado || !Estado.PuedeRecibir) return;

            if (!modoRecepcion)
            {
                if (Editable && (modificado || OrdenId == null))
                {
                    if (MessageBox.Show("Hay cambios sin guardar. Se guardará la orden antes de registrar la recepción. ¿Continuar?",
                            "Registrar recepción", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return;
                    if (!await GuardarAsync(mostrarMensaje: false)) return;
                }

                // Por defecto se asume que llegó todo lo que faltaba, al último costo conocido.
                foreach (var item in items)
                {
                    item.CantidadARecibir ??= item.Pendiente;
                    item.CostoARecibir ??= item.CostoEsperado;
                }
                items.ResetBindings();
                modoRecepcion = true;
                AplicarModo();
                dgvItems.CurrentCell = dgvItems.Rows.Count > 0 ? dgvItems.Rows[0].Cells[colRecibido.Index] : null;
                dgvItems.Focus();
                return;
            }

            if (dgvItems.IsCurrentCellInEditMode && !dgvItems.EndEdit()) return;
            if (OrdenId is not int ordenId) return;

            int llegan = items.Sum(i => i.CantidadARecibir ?? 0);
            if (llegan == 0)
            {
                MessageBox.Show("Cargue al menos una unidad recibida. Si lo que falta no va a llegar, cancele la recepción y " +
                                "cierre la orden con faltante o cancélela.", "Registrar recepción", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int faltan = items.Sum(i => DetalleOrdenReposicion.Pendiente(i.Pendiente, i.CantidadARecibir ?? 0));
            var deMas = items.Where(i => i.CantidadARecibir > i.Pendiente).ToList();
            int cambiosCosto = items.Count(i => i.CantidadARecibir > 0 && i.CostoARecibir is decimal c && c != i.CostoEsperado);

            string resumen =
                $"Se ingresarán {llegan} unidad(es) al stock.\n" +
                (deMas.Count > 0
                    ? $"• ¡Atención! Llega más de lo pedido: {string.Join(", ", deMas.Take(3).Select(i => $"{i.Titulo} (+{i.CantidadARecibir - i.Pendiente})"))}" +
                      (deMas.Count > 3 ? $" y {deMas.Count - 3} más.\n" : ".\n")
                    : "") +
                (cambiosCosto > 0
                    ? $"• {cambiosCosto} ítem(s) con costo distinto al esperado" + (chkActualizarCostos.Checked ? " (se actualizará el costo).\n" : " (no se actualizará).\n")
                    : "") +
                (faltan > 0
                    ? $"\nLa orden queda abierta: faltan {faltan} unidad(es)."
                    : "\nLa orden quedará RECIBIDA y no se podrá modificar.") +
                " ¿Confirmar la recepción?";

            if (MessageBox.Show(resumen, "Confirmar recepción", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            var solicitud = new RecepcionOrdenSolicitud
            {
                OrdenId = ordenId,
                Version = version,
                Remito = txtRemito.Text,
                ActualizarCostos = chkActualizarCostos.Checked,
                Lineas = items.Where(i => i.DetalleId != null)
                              .Select(i => (i.DetalleId!.Value, i.CantidadARecibir ?? 0, i.CostoARecibir ?? i.CostoEsperado))
                              .ToList(),
            };

            bool revisaPrecios = PermisoService.Instancia.TienePermiso(PreciosService.Permiso);
            int? entrega = null;
            await EjecutarAsync(async () =>
            {
                var r = await OrdenReposicionService.Instancia.RecibirAsync(solicitud, cts.Token);
                entrega = r.PreciosARevisar;
                MessageBox.Show(r.Mensaje + (entrega != null && !revisaPrecios ? "\n\nCambió el costo de algún libro: quedan precios de venta para revisar." : ""), r.Exito ? "Recepción registrada" : "No se pudo registrar la recepción",
                    MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (r.Exito || r.Desactualizada)
                {
                    if (r.Exito) txtRemito.Clear();
                    await RecargarAsync(ordenId, r.Exito ? "La recepción quedó registrada." : r.Mensaje);
                }
            }, "No se pudo registrar la recepción. No se modificó el stock.");
            if (entrega is int id && revisaPrecios) RevisarPrecios(ordenId, id);
        }

        private void RevisarPrecios(int ordenId, int recepcionId)
        {
            using var dlg = new DlgRevisarPrecios(recepcionId, OrdenReposicion.FormatearNumero(ordenId), ProveedorSeleccionado?.Empresa);
            dlg.ShowDialog(this);
        }

        private async Task VerRecepcionesAsync()
        {
            if (OrdenId is not int ordenId) return;
            // Mientras se carga una entrega sólo se consulta: anular otra recargaría la orden y se perdería lo cargado.
            bool puedeAnular = !modoRecepcion && Estado.PuedeAnularEntrega &&
                               PermisoService.Instancia.TienePermiso(OrdenReposicionService.PermisoAnularRecepcion);
            bool puedeDevolver = !modoRecepcion && PermisoService.Instancia.TienePermiso(DevolucionProveedorService.Permiso);
            (int RecepcionId, string Motivo)? anulacion = null;
            bool puedeRevisar = !modoRecepcion && PermisoService.Instancia.TienePermiso(PreciosService.Permiso);
            int? devolver = null, revisar = null;
            await EjecutarAsync(async () =>
            {
                var recepciones = await OrdenReposicionService.Instancia.ObtenerRecepcionesAsync(ordenId, cts.Token);
                using var frm = new FrmRecepcionesOrden(OrdenReposicion.FormatearNumero(ordenId), recepciones, puedeAnular, cerradaConFaltante, puedeDevolver, puedeRevisar);
                frm.ShowDialog(this);
                (anulacion, devolver, revisar) = (frm.Anulacion, frm.Devolver, frm.Revisar);
            }, "No se pudieron cargar las recepciones.");
            if (revisar is int aRevisar)
            {
                RevisarPrecios(ordenId, aRevisar);
                return;
            }
            if (devolver is int entrega)
            {
                using var frm = new FrmNuevaDevolucionProveedor(ProveedorSeleccionado?.ProveedorId, entrega);
                if (frm.ShowDialog(this) == DialogResult.OK)
                    await EjecutarAsync(() => RecargarAsync(ordenId, $"Se registró la devolución {DevolucionProveedor.FormatearNumero(frm.DevolucionId)}."),
                        "La devolución quedó registrada, pero no se pudo recargar la orden.");
                return;
            }
            if (anulacion is not var (recepcionId, motivo)) return;

            await EjecutarAsync(async () =>
            {
                var r = await OrdenReposicionService.Instancia.AnularRecepcionAsync(ordenId, recepcionId, version, motivo, cts.Token);
                MessageBox.Show(r.Mensaje, r.Exito ? "Entrega anulada" : "No se pudo anular la entrega",
                    MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                await RecargarAsync(ordenId, r.Mensaje);
            }, "No se pudo anular la entrega. No se modificó el stock.");
        }

        private async Task CerrarConFaltanteAsync()
        {
            if (ocupado || OrdenId is not int ordenId) return;
            if (PedirMotivoFaltante(this, OrdenReposicion.FormatearNumero(ordenId), items.Sum(i => i.Pendiente)) is not string motivo) return;

            await EjecutarAsync(async () =>
            {
                var r = await OrdenReposicionService.Instancia.CerrarConFaltanteAsync(ordenId, version, motivo, cts.Token);
                MessageBox.Show(r.Mensaje, "Cerrar con faltante", MessageBoxButtons.OK, r.Exito ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                await RecargarAsync(ordenId, r.Mensaje);
            }, "No se pudo cerrar la orden.");
        }

        /// <summary>Pide el motivo para cerrar una orden sin esperar lo que falta. También lo usa el listado de órdenes.</summary>
        internal static string? PedirMotivoFaltante(IWin32Window owner, string numero, int faltan) =>
            DlgTexto.Pedir(owner, $"Cerrar {numero} con faltante", $"Faltan {faltan} unidad(es) que ya no se esperan. Motivo (obligatorio):");

        #endregion

        #region Cierre y utilidades

        private void FrmOrdenReposicion_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (ocupado)
            {
                e.Cancel = true;
                return;
            }

            if (modoRecepcion && e.CloseReason == CloseReason.UserClosing)
            {
                // "Cancelar" en modo recepción vuelve a la vista normal sin registrar nada.
                if (MessageBox.Show("¿Salir sin registrar la recepción?", "Recepción", MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }
            else if (modificado && Editable && e.CloseReason == CloseReason.UserClosing &&
                     MessageBox.Show("Hay cambios sin guardar en la orden. ¿Descartarlos?", "Cambios sin guardar",
                         MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }

            timerBusqueda.Stop();
            cts.Cancel();
        }

        private async Task EjecutarAsync(Func<Task> accion, string mensajeError)
        {
            if (ocupado) return;
            ocupado = true;
            UseWaitCursor = true;
            panelPie.Enabled = panelCarga.Enabled = panelCabecera.Enabled = dgvItems.Enabled = false;
            try
            {
                await accion();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                MostrarError(mensajeError, ex);
            }
            finally
            {
                ocupado = false;
                UseWaitCursor = false;
                panelPie.Enabled = panelCarga.Enabled = panelCabecera.Enabled = dgvItems.Enabled = true;
            }
        }

        /// <summary>
        /// Muestra los datos actuales después de una operación. Si no se pueden leer, repite qué pasó con la operación, para que
        /// el error de lectura no se confunda con que no se hizo. Devuelve false en ese caso.
        /// </summary>
        private async Task<bool> RecargarAsync(int ordenId, string? resultado)
        {
            try
            {
                await CargarOrdenAsync(ordenId);
                AplicarModo();
                return true;
            }
            catch (Exception ex) when (!ManejadorErrores.EsCancelacion(ex, cts.Token))
            {
                MostrarError($"{resultado}\n\nNo se pudieron leer los datos actuales. Se va a cerrar la orden: vuelva a abrirla.", ex);
                modoRecepcion = modificado = false;   // lo que quedó en pantalla es viejo: no hay nada que confirmar
                ocupado = false;
                Close();
                return false;
            }
        }

        /// <summary>Si otro usuario modificó la orden, muestra los datos actuales en lugar de los que quedaron viejos.</summary>
        private async Task RecargarSiCambioAsync(ResultadoOperacion r)
        {
            if (!r.Desactualizada || OrdenId is not int id) return;
            await RecargarAsync(id, r.Mensaje);
        }

        private void MostrarError(string mensaje, Exception ex) => ManejadorErrores.Mostrar(this, ex, mensaje);

        #endregion
    }
}
