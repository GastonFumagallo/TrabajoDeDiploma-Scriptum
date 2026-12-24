using Vista.Comun;
using Controladora;
using Modelo;
using Servicios;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Punto de venta en una sola pantalla: encabezado (fecha, comprobante, usuario, cliente),
    /// carga rápida de libros (lector de código de barras o búsqueda por texto), carrito y panel de cierre
    /// (descuento, recargo del medio de pago, IVA, total, monto recibido y vuelto).
    ///
    /// La pantalla habla sólo con la fachada <see cref="FacadeVentas"/> (patrón Facade): de ella obtiene caja,
    /// catálogo, clientes, medios de pago y la vista previa de importes (<see cref="FacadeVentas.CalcularVenta"/>),
    /// arma la <see cref="SolicitudVenta"/> y el registro definitivo (precios, stock, transacción) lo hace
    /// <see cref="FacadeVentas.RegistrarVentaAsync"/>.
    /// </summary>
    public partial class FrmRealizarVenta : Form
    {
        #region Tipos auxiliares

        /// <summary>Línea del carrito enlazada a la grilla.</summary>
        public sealed class LineaCarrito
        {
            public int LibroId { get; init; }
            public string Producto { get; init; } = string.Empty;
            public string Titulo { get; init; } = string.Empty;
            /// <summary>Se actualiza si el servicio rechaza la venta porque el precio cambió.</summary>
            public decimal PrecioUnitario { get; set; }
            public int Cantidad { get; set; }
            public decimal Subtotal => PrecioUnitario * Cantidad;

            /// <summary>Stock al momento de cargar el catálogo. Validación de UI; la definitiva la hace el servicio.</summary>
            public int StockMaximo { get; set; }
        }

        /// <summary>Ítem del combo de clientes: texto buscable "Nombre — documento".</summary>
        private sealed record ClienteItem(ClienteDTO Cliente, bool EsConsumidorFinal)
        {
            public override string ToString() =>
                EsConsumidorFinal || Cliente.Documento == null ? Cliente.Nombre : $"{Cliente.Nombre} — {Cliente.Documento}";
        }

        /// <summary>Ítem de la lista de sugerencias de búsqueda.</summary>
        private sealed record SugerenciaLibro(LibroCatalogoDTO Libro, int Disponible)
        {
            public override string ToString() =>
                $"{Libro.Titulo} — {Libro.Autor}    ${Libro.Precio:N2}    (stock {Disponible})";
        }

        #endregion

        private const int MaxSugerencias = 30;

        private List<LibroCatalogoDTO> catalogo = new();
        private Dictionary<string, LibroCatalogoDTO> catalogoPorIsbn = new();
        private readonly BindingList<LineaCarrito> carrito = new();
        private LibroCatalogoDTO? libroSeleccionado;

        private ClienteItem? clienteActual;
        private ClienteItem? consumidorFinal;

        private CalculoVenta calculo = new(0, 0, 0, 0, 0, 0, 0, 0);   // carrito vacío; Recalcular() lo reemplaza
        private bool montoRecibidoEditado;   // si el cajero tipeó el monto, no se lo pisa al recalcular
        private bool actualizandoMonto;
        private bool procesando;
        private List<MetodoPago> medios = new();
        private bool dividido;               // el pago se reparte entre cbMetodoPago (numImporte) y cbResto (lo que falta)
        private bool actualizandoResto;
        private int? ultimaVentaId;
        private EstadoCuenta? cuenta;        // del cliente elegido; null = todavía no se sabe
        private int? cuentaPedida;           // cliente cuya cuenta ya se consultó (o se está consultando)

        private readonly System.Windows.Forms.Timer timerBusqueda = new() { Interval = 150 };
        private readonly System.Windows.Forms.Timer timerReloj = new() { Interval = 30_000 };
        private readonly CancellationTokenSource cts = new();
        private CajaActivaDTO? caja;   // la que muestra el encabezado; la venta se valida igual en FacadeVentas

        public FrmRealizarVenta()
        {
            InitializeComponent();

            ConfigurarCarrito();
            ConfigurarBusqueda();
            ConfigurarCliente();
            ConfigurarCierre();
            FilasAdaptables.Activar(this, panelEncabezado, AcomodarEncabezado);
            FilasAdaptables.Activar(this, panelCarga, AcomodarBuscador);
            FilasAdaptables.Activar(this, this, AcomodarCierre);

            btnVolver.Click += (_, _) => Volver();
            FormClosing += FrmRealizarVenta_FormClosing;
            Disposed += (_, _) => { timerBusqueda.Dispose(); timerReloj.Dispose(); cts.Dispose(); };

            timerReloj.Tick += (_, _) => ActualizarEncabezado();
        }

        #region Carga inicial

        /// <summary>
        /// Encabezado: cliente y "Volver" a la derecha y los datos de la venta en lo que queda (en dos renglones si hace falta).
        /// </summary>
        private void AcomodarEncabezado()
        {
            int Px(int v) => FilasAdaptables.Px(this, v);

            int derecha = panelEncabezado.ClientSize.Width - Px(12) - btnVolver.Width - Px(14);
            int enUnRenglon = flpInfoVenta.Controls.Cast<Control>().Sum(c => c.PreferredSize.Width + c.Margin.Horizontal);
            int libre = derecha - flpInfoVenta.Left - Px(12) - btnConsumidorFinal.Width - btnNuevoCliente.Width - Px(12);
            cbCliente.Width = Math.Clamp(libre - enUnRenglon, Px(200), Px(274));
            btnNuevoCliente.Left = derecha - btnNuevoCliente.Width;
            btnConsumidorFinal.Left = btnNuevoCliente.Left - Px(6) - btnConsumidorFinal.Width;
            cbCliente.Left = btnConsumidorFinal.Left - Px(6) - cbCliente.Width;
            lblClienteTitulo.Left = cbCliente.Left;
            lblDeuda.Left = lblClienteTitulo.Right + Px(6);
            lblDeuda.Width = btnNuevoCliente.Right - lblDeuda.Left;

            int ancho = Math.Max(Px(120), cbCliente.Left - Px(12) - flpInfoVenta.Left);
            flpInfoVenta.WrapContents = enUnRenglon > ancho;
            flpInfoVenta.Top = Px(flpInfoVenta.WrapContents ? 44 : 50);
            flpInfoVenta.Size = new Size(ancho, Math.Max(Px(26), flpInfoVenta.GetPreferredSize(new Size(ancho, 0)).Height));
            panelEncabezado.Height = Math.Max(Px(84), flpInfoVenta.Bottom + Px(4));
        }

        /// <summary>
        /// Si falta alto, el panel de cobro se desplaza: "Registrar venta" siempre se puede alcanzar.
        /// Se ensancha lo que ocupa la barra, para que no aparezca también la horizontal.
        /// </summary>
        private void AcomodarCierre()
        {
            int alto = ClientSize.Height - panelEncabezado.Height - lblAtajos.Height;
            bool falta = alto < btnCancelar.Bottom - panelCierre.AutoScrollPosition.Y;
            panelCierre.Width = FilasAdaptables.Px(this, 380) + (falta ? SystemInformation.VerticalScrollBarWidth : 0);
            panelCierre.AutoScroll = falta;
        }

        /// <summary>El buscador se angosta para que "Agregar" siempre se vea.</summary>
        private void AcomodarBuscador()
        {
            int Px(int v) => FilasAdaptables.Px(this, v);

            int derecha = panelCarga.ClientSize.Width - Px(12);
            txtBuscar.Width = Math.Clamp(derecha - btnAgregar.Width - numCantidad.Width - Px(22) - txtBuscar.Left, Px(100), Px(560));
            lblBuscarTitulo.Width = txtBuscar.Width;
            numCantidad.Left = lblCantidadTitulo.Left = lblEstado.Left = txtBuscar.Right + Px(12);
            btnAgregar.Left = numCantidad.Right + Px(10);
            lblSeleccion.Width = txtBuscar.Width;
            lblEstado.Width = Math.Max(Px(100), derecha - lblEstado.Left);
        }

        /// <summary>Cliente con el que arranca la primera venta (por ejemplo, el de una devolución). null = Consumidor Final.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int? ClienteInicial { get; set; }

        private async void FrmRealizarVenta_Load(object sender, EventArgs e)
        {
            ActualizarEncabezado();
            timerReloj.Start();
            Recalcular();

            try
            {
                UseWaitCursor = true;
                panelCarga.Enabled = panelCierre.Enabled = panelEncabezado.Enabled = false;
                await Task.WhenAll(CargarCatalogoAsync(), CargarClientesAsync(ClienteInicial), CargarMetodosPagoAsync(), CargarCajaAsync());
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                MostrarError("No se pudieron cargar los datos del punto de venta.", ex);
            }
            finally
            {
                UseWaitCursor = false;
                panelCarga.Enabled = panelCierre.Enabled = panelEncabezado.Enabled = true;
            }

            txtBuscar.Focus();
        }

        private async Task CargarCajaAsync()
        {
            caja = await FacadeVentas.Instancia.ObtenerCajaActivaAsync(cts.Token);
            ActualizarEncabezado();
        }

        private async Task CargarCatalogoAsync()
        {
            catalogo = await FacadeVentas.Instancia.ObtenerCatalogoAsync(cts.Token);
            catalogoPorIsbn = catalogo
                .Select(l => (Libro: l, Isbn: Libro.NormalizarISBN(l.ISBN)))
                .Where(x => x.Isbn != null)
                .GroupBy(x => x.Isbn!)
                .ToDictionary(g => g.Key, g => g.First().Libro);

            // Refresca el tope de stock de lo que ya está en el carrito.
            var stockPorId = catalogo.ToDictionary(l => l.Id, l => l.Stock);
            foreach (var linea in carrito)
                linea.StockMaximo = stockPorId.TryGetValue(linea.LibroId, out int stock) ? stock : 0;

            if (libroSeleccionado != null)
                SeleccionarLibro(catalogo.FirstOrDefault(l => l.Id == libroSeleccionado.Id), moverFoco: false);
        }

        private async Task CargarClientesAsync(int? seleccionarClienteId = null)
        {
            // Activos, con Consumidor Final primero (lo crea si no existe).
            var clientes = await FacadeVentas.Instancia.ObtenerClientesAsync(cts.Token);
            var items = clientes.Select(c => new ClienteItem(c, c.EsConsumidorFinal)).ToList();
            consumidorFinal = items.FirstOrDefault(i => i.EsConsumidorFinal);

            cbCliente.DataSource = items;
            var aSeleccionar = items.FirstOrDefault(i => i.Cliente.CLIDTO_ID == (seleccionarClienteId ?? clienteActual?.Cliente.CLIDTO_ID))
                               ?? consumidorFinal;
            EstablecerCliente(aSeleccionar);
        }

        private async Task CargarMetodosPagoAsync()
        {
            var metodos = await FacadeVentas.Instancia.ObtenerMediosPagoAsync(cts.Token);
            int? anterior = MetodoSeleccionado?.MP_ID, resto = MetodoResto?.MP_ID;
            medios = metodos;

            cbMetodoPago.DataSource = metodos;
            cbMetodoPago.DisplayMember = nameof(MetodoPago.MP_Nombre);
            cbMetodoPago.ValueMember = nameof(MetodoPago.MP_ID);

            // Por defecto: el que estaba elegido, si no Efectivo, si no el primero.
            var porDefecto = metodos.FirstOrDefault(m => m.MP_ID == anterior)
                             ?? metodos.FirstOrDefault(FacadeVentas.Instancia.EsEfectivo)
                             ?? metodos.FirstOrDefault();
            cbMetodoPago.SelectedItem = porDefecto;

            // Si uno de los dos medios ya no está, la división no se puede sostener.
            if (dividido && (MetodoSeleccionado?.MP_ID != anterior || medios.All(m => m.MP_ID != resto)))
                Dividir(false);
            CargarResto(resto);
            Recalcular();
        }

        private void ActualizarEncabezado()
        {
            lblFecha.Text = $"Fecha: {DateTime.Now:dd/MM/yyyy HH:mm}";
            lblUsuario.Text = caja is null
                ? $"Usuario: {UsuarioActual} · ⚠ SIN CAJA ABIERTA (no se puede cobrar)"
                : $"Usuario: {UsuarioActual} · Caja #{caja.Id}";
            lblComprobante.Text = ultimaVentaId is int id
                ? $"Comprobante: nuevo · última {Venta.FormatearComprobante(id)}"
                : "Comprobante: nuevo";
            AcomodarEncabezado();
            AcomodarCierre();
        }

        private static string UsuarioActual => PermisoService.Instancia.UsuarioActual?.USU_Nombre ?? "—";

        #endregion

        #region Cliente

        private void ConfigurarCliente()
        {
            cbCliente.DropDownStyle = ComboBoxStyle.DropDown;
            cbCliente.SelectionChangeCommitted += (_, _) =>
            {
                if (cbCliente.SelectedItem is ClienteItem item) EstablecerCliente(item);
            };
            // Si el texto tipeado no corresponde a ningún cliente, se vuelve al último válido.
            cbCliente.Validating += (_, _) =>
            {
                var item = cbCliente.SelectedItem as ClienteItem
                           ?? (cbCliente.DataSource as List<ClienteItem>)?
                               .FirstOrDefault(i => string.Equals(i.ToString(), cbCliente.Text.Trim(), StringComparison.OrdinalIgnoreCase));
                EstablecerCliente(item ?? clienteActual ?? consumidorFinal);
            };
            cbCliente.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    txtBuscar.Focus();   // dispara Validating y vuelve a la carga de productos
                }
            };

            btnConsumidorFinal.Click += (_, _) => EstablecerCliente(consumidorFinal);
            btnNuevoCliente.Click += async (_, _) => await AltaRapidaClienteAsync();
            btnNuevoCliente.Visible = PermisoService.Instancia.TienePermiso("AgregarCliente");
            toolTip.SetToolTip(btnNuevoCliente, "Dar de alta un cliente nuevo");
            lblDeuda.ForeColor = ScriptumTheme.Advertencia;
            toolTip.SetToolTip(lblDeuda, "Deuda de su cuenta corriente. Se le puede vender igual con otro medio de pago.");
        }

        private void EstablecerCliente(ClienteItem? item)
        {
            if (item == null) return;
            bool cambio = !Equals(clienteActual, item);
            clienteActual = item;
            if (!Equals(cbCliente.SelectedItem, item))
                cbCliente.SelectedItem = item;
            if (!cambio) return;
            lblDeuda.Visible = false;   // era del cliente anterior
            MostrarCuenta();
        }

        private async Task AltaRapidaClienteAsync()
        {
            int? nuevoId;
            using (var frm = new FrmEditarCliente(null))
            {
                if (frm.ShowDialog(this) != DialogResult.OK) return;
                nuevoId = frm.ClienteId;
            }

            try
            {
                // Se recarga la lista y el cliente recién creado (o reactivado) queda seleccionado.
                await CargarClientesAsync(nuevoId);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                MostrarError("No se pudo actualizar la lista de clientes.", ex);
            }
        }

        #endregion

        #region Búsqueda y carga de productos

        private void ConfigurarBusqueda()
        {
            timerBusqueda.Tick += (_, _) => { timerBusqueda.Stop(); MostrarSugerencias(); };
            txtBuscar.TextChanged += (_, _) => { timerBusqueda.Stop(); timerBusqueda.Start(); };
            txtBuscar.KeyDown += txtBuscar_KeyDown;
            txtBuscar.Leave += (_, _) => BeginInvoke(() => { if (!lstSugerencias.Focused) OcultarSugerencias(); });

            lstSugerencias.KeyDown += lstSugerencias_KeyDown;
            lstSugerencias.MouseClick += (_, _) => ElegirSugerencia();
            lstSugerencias.Leave += (_, _) => BeginInvoke(() => { if (!txtBuscar.Focused) OcultarSugerencias(); });

            numCantidad.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AgregarSeleccionado((int)numCantidad.Value);
                }
            };
            btnAgregar.Click += (_, _) => AgregarSeleccionado((int)numCantidad.Value);
            numCantidad.Maximum = 100_000;
        }

        private void txtBuscar_KeyDown(object? sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Enter:
                    e.SuppressKeyPress = true;
                    timerBusqueda.Stop();
                    ResolverBusqueda();
                    break;
                case Keys.Down when lstSugerencias.Visible && lstSugerencias.Items.Count > 0:
                    e.SuppressKeyPress = true;
                    lstSugerencias.Focus();
                    lstSugerencias.SelectedIndex = Math.Max(0, lstSugerencias.SelectedIndex);
                    break;
            }
        }

        private void lstSugerencias_KeyDown(object? sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Enter:
                    e.SuppressKeyPress = true;
                    ElegirSugerencia();
                    break;
                case Keys.Up when lstSugerencias.SelectedIndex <= 0:
                    e.SuppressKeyPress = true;
                    txtBuscar.Focus();
                    break;
            }
        }

        /// <summary>
        /// Enter en el buscador. Prioridad: 1) código de barras/ISBN exacto → se agrega 1 unidad directo
        /// (flujo de lector); 2) sugerencia resaltada o resultado único → se selecciona; 3) si no, se muestran opciones.
        /// </summary>
        private void ResolverBusqueda()
        {
            string texto = txtBuscar.Text.Trim();
            if (texto.Length == 0) return;

            var isbn = Libro.NormalizarISBN(texto);
            if (isbn != null && isbn.Length >= 8 && catalogoPorIsbn.TryGetValue(isbn, out var porCodigo))
            {
                OcultarSugerencias();
                SeleccionarLibro(porCodigo, moverFoco: false);
                if (AgregarSeleccionado(1))
                    txtBuscar.Clear();
                return;
            }

            var coincidencias = BuscarEnCatalogo(texto).Take(2).ToList();
            if (coincidencias.Count == 1)
            {
                OcultarSugerencias();
                SeleccionarLibro(coincidencias[0], moverFoco: true);
            }
            else if (coincidencias.Count == 0)
            {
                MostrarEstado($"No se encontró ningún libro para \"{texto}\".", esError: true);
            }
            else
            {
                MostrarSugerencias();
                lstSugerencias.Focus();
                lstSugerencias.SelectedIndex = 0;
            }
        }

        private IEnumerable<LibroCatalogoDTO> BuscarEnCatalogo(string texto) =>
            catalogo.Where(l => Contiene(l.Titulo, texto) || Contiene(l.Autor, texto) || Contiene(l.Editorial, texto)
                                || (l.ISBN?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false))
                    .OrderBy(l => l.Titulo);

        private static bool Contiene(string? campo, string texto) =>
            campo?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false;

        private void MostrarSugerencias()
        {
            string texto = txtBuscar.Text.Trim();
            if (texto.Length < 2)
            {
                OcultarSugerencias();
                return;
            }

            var sugerencias = BuscarEnCatalogo(texto)
                .Take(MaxSugerencias)
                .Select(l => new SugerenciaLibro(l, StockDisponible(l)))
                .ToArray();

            if (sugerencias.Length == 0)
            {
                OcultarSugerencias();
                return;
            }

            lstSugerencias.BeginUpdate();
            lstSugerencias.Items.Clear();
            lstSugerencias.Items.AddRange(sugerencias);
            lstSugerencias.EndUpdate();

            // Se ubica justo debajo del buscador, por encima de la grilla.
            var origen = PointToClient(txtBuscar.Parent!.PointToScreen(txtBuscar.Location));
            lstSugerencias.Location = new Point(origen.X, origen.Y + txtBuscar.Height + 2);
            lstSugerencias.Width = Math.Max(txtBuscar.Width, 760);
            lstSugerencias.Height = Math.Min(260, lstSugerencias.ItemHeight * sugerencias.Length + 6);
            lstSugerencias.Visible = true;
            lstSugerencias.BringToFront();
        }

        private void OcultarSugerencias() => lstSugerencias.Visible = false;

        private void ElegirSugerencia()
        {
            if (lstSugerencias.SelectedItem is not SugerenciaLibro s) return;
            OcultarSugerencias();
            SeleccionarLibro(s.Libro, moverFoco: true);
        }

        private int CantidadEnCarrito(int libroId) => carrito.Where(l => l.LibroId == libroId).Sum(l => l.Cantidad);

        private int StockDisponible(LibroCatalogoDTO libro) => libro.Stock - CantidadEnCarrito(libro.Id);

        /// <summary>Muestra el libro elegido (precio y stock visibles) y, si se pide, pasa el foco a la cantidad.</summary>
        private void SeleccionarLibro(LibroCatalogoDTO? libro, bool moverFoco)
        {
            libroSeleccionado = libro;
            if (libro == null)
            {
                lblSeleccion.Text = string.Empty;
                return;
            }

            int disponible = StockDisponible(libro);
            lblSeleccion.Text = $"{libro.Titulo} — ${libro.Precio:N2} — Stock disponible: {disponible}";
            lblSeleccion.ForeColor = disponible > 0 ? ScriptumTheme.TextoSubtitulo : ScriptumTheme.Advertencia;
            numCantidad.Value = 1;

            if (moverFoco)
            {
                numCantidad.Focus();
                numCantidad.Select(0, numCantidad.Text.Length);
            }
        }

        /// <summary>Agrega (o suma a la línea existente) validando contra el stock en memoria.</summary>
        private bool AgregarSeleccionado(int cantidad)
        {
            if (procesando) return false;
            var libro = libroSeleccionado;
            if (libro == null)
            {
                MostrarEstado("Busque y seleccione un libro primero.", esError: true);
                txtBuscar.Focus();
                return false;
            }

            int disponible = StockDisponible(libro);
            if (cantidad > disponible)
            {
                MostrarEstado(disponible <= 0
                    ? $"Sin stock disponible de '{libro.Titulo}'."
                    : $"Stock insuficiente de '{libro.Titulo}': disponible {disponible}.", esError: true);
                System.Media.SystemSounds.Beep.Play();
                return false;
            }

            var existente = carrito.FirstOrDefault(l => l.LibroId == libro.Id);
            if (existente != null)
            {
                existente.Cantidad += cantidad;
                carrito.ResetItem(carrito.IndexOf(existente));
            }
            else
            {
                existente = new LineaCarrito
                {
                    LibroId = libro.Id,
                    Producto = $"{libro.Titulo} — {libro.Autor}",
                    Titulo = libro.Titulo,
                    PrecioUnitario = libro.Precio,
                    Cantidad = cantidad,
                    StockMaximo = libro.Stock,
                };
                carrito.Add(existente);
            }

            SeleccionarFilaCarrito(existente);
            MostrarEstado($"Agregado: {cantidad} × {libro.Titulo}", esError: false);
            Recalcular();

            // Listo para el próximo producto.
            libroSeleccionado = null;
            lblSeleccion.Text = string.Empty;
            numCantidad.Value = 1;
            txtBuscar.Clear();
            txtBuscar.Focus();
            return true;
        }

        private void MostrarEstado(string mensaje, bool esError)
        {
            lblEstado.Text = mensaje;
            lblEstado.ForeColor = esError ? ScriptumTheme.Error : ScriptumTheme.TextoSubtitulo;
        }

        #endregion

        #region Carrito

        private void ConfigurarCarrito()
        {
            typeof(DataGridView)
                .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?
                .SetValue(dgvCarrito, true);

            dgvCarrito.AutoGenerateColumns = false;
            dgvCarrito.DataSource = carrito;
            colPrecio.DefaultCellStyle.Format = "N2";
            colSubtotal.DefaultCellStyle.Format = "N2";
            colPrecio.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            colSubtotal.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            colCantidad.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            dgvCarrito.CellContentClick += dgvCarrito_CellContentClick;
            dgvCarrito.CellValidating += dgvCarrito_CellValidating;
            dgvCarrito.CellEndEdit += (_, e) =>
            {
                GrillaHelper.LimpiarErrorCelda(dgvCarrito, e.RowIndex, e.ColumnIndex);
                carrito.ResetItem(e.RowIndex);
                Recalcular();
            };
            dgvCarrito.DataError += (_, e) => e.Cancel = true;
            dgvCarrito.KeyDown += dgvCarrito_KeyDown;
            carrito.ListChanged += (_, _) => btnRegistrar.Enabled = !procesando && carrito.Count > 0;
        }

        private LineaCarrito? LineaActual => dgvCarrito.CurrentRow?.DataBoundItem as LineaCarrito;

        private void dgvCarrito_CellContentClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || procesando || dgvCarrito.Rows[e.RowIndex].DataBoundItem is not LineaCarrito linea) return;

            if (e.ColumnIndex == colMenos.Index) CambiarCantidad(linea, -1);
            else if (e.ColumnIndex == colMas.Index) CambiarCantidad(linea, +1);
            else if (e.ColumnIndex == colQuitar.Index) QuitarLinea(linea);
        }

        private void dgvCarrito_KeyDown(object? sender, KeyEventArgs e)
        {
            if (dgvCarrito.IsCurrentCellInEditMode || procesando || LineaActual is not LineaCarrito linea) return;

            switch (e.KeyCode)
            {
                case Keys.Delete:
                    QuitarLinea(linea);
                    e.Handled = true;
                    break;
                case Keys.Add or Keys.Oemplus:
                    CambiarCantidad(linea, +1);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.Subtract or Keys.OemMinus:
                    CambiarCantidad(linea, -1);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
            }
        }

        private void CambiarCantidad(LineaCarrito linea, int delta)
        {
            int nueva = linea.Cantidad + delta;
            if (nueva < 1)
            {
                MostrarEstado("La cantidad mínima es 1. Use \"Quitar\" (Supr) para sacar la línea.", esError: true);
                return;
            }
            if (nueva > linea.StockMaximo)
            {
                MostrarEstado($"Stock disponible: {linea.StockMaximo}.", esError: true);
                System.Media.SystemSounds.Beep.Play();
                return;
            }

            linea.Cantidad = nueva;
            carrito.ResetItem(carrito.IndexOf(linea));
            Recalcular();
        }

        private void QuitarLinea(LineaCarrito linea)
        {
            int indice = carrito.IndexOf(linea);
            carrito.Remove(linea);
            MostrarEstado($"Quitado: {linea.Producto}", esError: false);
            Recalcular();

            if (carrito.Count > 0)
                dgvCarrito.CurrentCell = dgvCarrito.Rows[Math.Min(indice, carrito.Count - 1)].Cells[colProducto.Index];
            else
                txtBuscar.Focus();
        }

        private void SeleccionarFilaCarrito(LineaCarrito linea)
        {
            int i = carrito.IndexOf(linea);
            if (i >= 0 && i < dgvCarrito.Rows.Count)
                dgvCarrito.CurrentCell = dgvCarrito.Rows[i].Cells[colProducto.Index];
        }

        private void dgvCarrito_CellValidating(object? sender, DataGridViewCellValidatingEventArgs e)
        {
            // El evento también se dispara al salir de una celda sin editarla: ahí no hay nada que validar, y cancelar
            // dejaría trabada la grilla (por ejemplo, si el libro se quedó sin stock después de agregarlo).
            if (!dgvCarrito.IsCurrentCellInEditMode) return;
            if (e.ColumnIndex != colCantidad.Index || dgvCarrito.Rows[e.RowIndex].DataBoundItem is not LineaCarrito linea) return;

            if (!int.TryParse(Convert.ToString(e.FormattedValue), out int nueva) || nueva < 1)
            {
                GrillaHelper.MostrarErrorCelda(dgvCarrito, e.RowIndex, e.ColumnIndex, "La cantidad debe ser un número entero mayor a 0.");
                e.Cancel = true;
            }
            else if (nueva > linea.StockMaximo)
            {
                GrillaHelper.MostrarErrorCelda(dgvCarrito, e.RowIndex, e.ColumnIndex, $"Stock disponible: {linea.StockMaximo}.");
                e.Cancel = true;
            }
        }

        #endregion

        #region Cierre: importes, medio de pago y vuelto

        private void ConfigurarCierre()
        {
            numDescuento.Maximum = FacadeVentas.Instancia.DescuentoMaximoPorcentaje;
            // El descuento manual requiere permiso (el Administrador siempre lo tiene).
            numDescuento.Enabled = PermisoService.Instancia.TienePermiso("AplicarDescuento");
            numDescuento.ValueChanged += (_, _) => Recalcular();

            cbMetodoPago.SelectedIndexChanged += (_, _) =>
            {
                OlvidarCuenta();
                montoRecibidoEditado = false;  // al cambiar de medio, se vuelve a proponer el total
                CargarResto(MetodoResto?.MP_ID);
                Recalcular();
            };
            cbResto.SelectedIndexChanged += (_, _) =>
            {
                if (actualizandoResto) return;
                OlvidarCuenta();
                montoRecibidoEditado = false;
                Recalcular();
            };
            btnDividir.Click += (_, _) => AlternarDivision();
            numImporte.ValueChanged += (_, _) => Recalcular();
            numImporte.Enter += (_, _) => numImporte.Select(0, numImporte.Text.Length);
            numImporte.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                Recalcular();
                if (numMontoRecibido.Enabled) numMontoRecibido.Focus(); else btnRegistrar.Focus();
            };
            toolTip.SetToolTip(numImporte, "Lo que se cobra con este medio, con su recargo o descuento incluido.");
            numMontoRecibido.ValueChanged += (_, _) =>
            {
                if (actualizandoMonto) return;
                montoRecibidoEditado = true;
                Recalcular();
            };
            numMontoRecibido.Enter += (_, _) => numMontoRecibido.Select(0, numMontoRecibido.Text.Length);
            numMontoRecibido.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    btnRegistrar.PerformClick();
                }
            };

            btnRegistrar.Click += async (_, _) => await RegistrarVentaAsync();
            btnCancelar.Click += (_, _) => CancelarVenta();
            btnImprimir.Click += async (_, _) => await ImprimirUltimoTicketAsync();
            btnMediosPago.Click += async (_, _) => await GestionarMediosPagoAsync();
            toolTip.SetToolTip(btnMediosPago, "Administrar medios de pago");
            btnMediosPago.Visible = PermisoService.Instancia.TienePermiso(ControladoraMetodosPago.PermisoGestionar);

            btnRegistrar.Enabled = false;
            btnImprimir.Enabled = false;
        }

        private MetodoPago? MetodoSeleccionado => cbMetodoPago.SelectedItem as MetodoPago;

        private MetodoPago? MetodoResto => cbResto.SelectedItem as MetodoPago;

        /// <summary>Los pagos cargados: uno, o dos si se dividió. Con ellos se calcula y se registra.</summary>
        private List<PagoPropuesto> Pagos => MetodoSeleccionado is not { } primero ? []
            : dividido && MetodoResto is { } resto ? [new(primero, numImporte.Value), new(resto)]
            : [new(primero)];

        private bool EsEfectivo => Pagos.Any(p => FacadeVentas.Instancia.EsEfectivo(p.Metodo));

        /// <summary>Lo que hay que cobrar en efectivo: todo, o sólo esa parte si el pago está dividido.</summary>
        private static decimal ParteEfectivo(CalculoVenta c) =>
            c.Pagos.Where(p => FacadeVentas.Instancia.EsEfectivo(p.Metodo)).Sum(p => p.Importe);

        /// <summary>El segundo medio puede ser cualquiera menos el primero. Conserva el pedido si sigue disponible.</summary>
        private void CargarResto(int? preferido)
        {
            var primero = MetodoSeleccionado;
            var opciones = medios.Where(m => m.MP_ID != primero?.MP_ID).ToList();
            actualizandoResto = true;
            cbResto.BeginUpdate();
            cbResto.Items.Clear();
            cbResto.DisplayMember = nameof(MetodoPago.MP_Nombre);
            cbResto.Items.AddRange(opciones.ToArray<object>());
            // Lo habitual es combinar efectivo con otro medio. Fiar se elige a propósito: nunca se propone.
            cbResto.SelectedItem = opciones.FirstOrDefault(m => m.MP_ID == preferido)
                ?? opciones.FirstOrDefault(m => !EsFiado(m) && FacadeVentas.Instancia.EsEfectivo(m) != FacadeVentas.Instancia.EsEfectivo(primero))
                ?? opciones.FirstOrDefault();
            cbResto.EndUpdate();
            actualizandoResto = false;
        }

        private void AlternarDivision()
        {
            if (!btnDividir.Enabled) return;
            Dividir(!dividido);
            Recalcular();
            if (dividido) numImporte.Focus(); else cbMetodoPago.Focus();
        }

        private void Dividir(bool valor)
        {
            dividido = valor;
            montoRecibidoEditado = false;
            numImporte.Value = 0;
            numImporte.Visible = cbResto.Visible = lblResto.Visible = valor;
            cbMetodoPago.Width = valor ? cbResto.Width : btnMediosPago.Left - cbMetodoPago.Left - (cbMetodoPago.Left / 2);
            btnDividir.Text = valor ? "Quitar división (F7)" : "Dividir pago (F7)";
        }

        #region Cuenta corriente

        private static bool EsFiado(MetodoPago m) => m.MP_Tipo == TipoMedioPago.CuentaCorriente;

        private bool SeFia => Pagos.Any(p => EsFiado(p.Metodo));

        /// <summary>Lo que se anota en la cuenta corriente, con su recargo: todo, o sólo esa parte.</summary>
        private static decimal ParteFiada(CalculoVenta c) => c.Pagos.Where(p => EsFiado(p.Metodo)).Sum(p => p.Importe);

        /// <summary>Para volver a consultarla: pudo cambiar por una venta, un cobro o el límite.</summary>
        private void OlvidarCuenta() => (cuenta, cuentaPedida) = (null, null);

        /// <summary>Se necesita uno de estos permisos para ver lo que debe un cliente.</summary>
        private static bool PuedeVerCuenta => PermisoService.Instancia.TienePermiso(CuentaCorrienteService.PermisoVender)
                                              || PermisoService.Instancia.TienePermiso(CuentaCorrienteService.PermisoCobrar);

        /// <summary>
        /// Avisa si el cliente debe, pague como pague, y cuánto se le puede fiar, en rojo si no alcanza. Son avisos: la regla
        /// la aplica FacadeVentas con el saldo de ese momento, y sólo a lo que se fía.
        /// </summary>
        private void MostrarCuenta()
        {
            int? clienteId = clienteActual is { EsConsumidorFinal: false } elegido ? elegido.Cliente.CLIDTO_ID : null;
            if (clienteId != null && cuenta?.ClienteId == clienteId)
            {
                lblDeuda.Text = "⚠ " + cuenta.AvisoDeuda;
                lblDeuda.Visible = cuenta.AvisoDeuda != null;
            }
            else if (clienteId != null && cuentaPedida != clienteId && PuedeVerCuenta)
                _ = CargarCuentaAsync(clienteId.Value);

            lblCuenta.Visible = SeFia;
            if (!SeFia) return;

            string? rechazo = null;
            if (clienteActual is not { EsConsumidorFinal: false } cliente)
                (lblCuenta.Text, rechazo) = ("⚠ Elegí un cliente", EstadoCuenta.FaltaCliente);
            else if (cuenta?.ClienteId == cliente.Cliente.CLIDTO_ID)
            {
                rechazo = cuenta.MotivoRechazo(ParteFiada(calculo));
                lblCuenta.Text = cuenta is { Limite: 0m, Saldo: >= 0m } ? "⚠ Sin cuenta corriente" : $"Disponible: {Moneda(Math.Max(0m, cuenta.Disponible))}";
            }
            else
                lblCuenta.Text = "";   // se está consultando
            lblCuenta.ForeColor = rechazo == null ? ScriptumTheme.Exito : ScriptumTheme.Error;
            toolTip.SetToolTip(lblCuenta, rechazo ?? "Lo que se le puede fiar hoy, según su límite y lo que debe.");
        }

        private async Task CargarCuentaAsync(int clienteId)
        {
            cuentaPedida = clienteId;
            try
            {
                var estado = await FacadeVentas.Instancia.ObtenerEstadoCuentaAsync(clienteId, cts.Token);
                if (cuentaPedida != clienteId || clienteActual?.Cliente.CLIDTO_ID != clienteId) return;   // ya se eligió otro
                cuenta = estado;
                MostrarCuenta();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception)
            {
                if (IsDisposed || cuentaPedida != clienteId) return;
                lblCuenta.Text = "No se pudo consultar";   // al registrar se controla igual
                lblDeuda.Visible = false;
            }
        }

        #endregion

        private decimal SubtotalCarrito => carrito.Sum(l => l.Subtotal);

        /// <summary>Recalcula y muestra todos los importes. Es la única fuente de los totales en pantalla.</summary>
        private void Recalcular()
        {
            var pagos = Pagos;
            bool efectivo = EsEfectivo;

            // Primero sin monto recibido para conocer el total y proponerlo como "pago exacto".
            var previo = FacadeVentas.Instancia.CalcularVenta(SubtotalCarrito, numDescuento.Value, pagos, null);
            if (!efectivo || !montoRecibidoEditado)
                FijarMontoRecibido(efectivo ? ParteEfectivo(previo) : previo.Total);

            calculo = FacadeVentas.Instancia.CalcularVenta(SubtotalCarrito, numDescuento.Value, pagos, numMontoRecibido.Value);

            lblSubtotal.Text = Moneda(calculo.Subtotal);
            lblDescuento.Text = calculo.Descuento == 0 ? Moneda(0) : "-" + Moneda(calculo.Descuento);
            lblAjuste.Text = (calculo.AjusteMedioPago > 0 ? "+" : "") + Moneda(calculo.AjusteMedioPago);
            lblAjusteTitulo.Text = calculo.AjusteMedioPago switch
            {
                > 0 => "Recargo medio de pago",
                < 0 => "Descuento medio de pago",
                _ => "Recargo/desc. medio pago",
            };
            lblIVA.Text = Moneda(calculo.IVA);
            lblTotal.Text = Moneda(calculo.Total);

            MostrarResto();
            MostrarCuenta();
            btnDividir.Enabled = !procesando && (dividido || (carrito.Count > 0 && medios.Count > 1));

            numMontoRecibido.Enabled = efectivo && !procesando;
            lblRecibidoTitulo.Text = !efectivo ? (pagos.Count > 0 && pagos.All(p => EsFiado(p.Metodo)) ? "Monto a fiar" : "Monto a cobrar") : dividido ? "Recibido en efectivo (F6)" : "Monto recibido (F6)";
            if (calculo.PagoInsuficiente && carrito.Count > 0)
            {
                lblVueltoTitulo.Text = "Falta";
                lblVuelto.Text = Moneda(calculo.Total - calculo.Recibido);
                lblVuelto.ForeColor = ScriptumTheme.Error;
            }
            else
            {
                lblVueltoTitulo.Text = "Vuelto";
                lblVuelto.Text = Moneda(calculo.Vuelto);
                lblVuelto.ForeColor = ScriptumTheme.Exito;
            }

            btnRegistrar.Enabled = !procesando && carrito.Count > 0;
        }

        /// <summary>Cuánto toca al segundo medio, o por qué no se puede dividir así.</summary>
        private void MostrarResto()
        {
            if (!dividido) return;
            bool hayError = calculo.ErrorPagos != null;
            if (!hayError && calculo.Pagos.LastOrDefault() is { } resto)
            {
                decimal ajuste = resto.Metodo.MP_PorcentajeAjuste;
                lblResto.Text = Moneda(resto.Importe) + (ajuste == 0 ? "" : $" ({ajuste:+0.##;-0.##} %)");
            }
            else if (numImporte.Value == 0)
                lblResto.Text = "Cargá el importe del primer medio";
            else
                lblResto.Text = "Tiene que ser menor a " +
                    Moneda(FacadeVentas.Instancia.CalcularVenta(SubtotalCarrito, numDescuento.Value, MetodoSeleccionado, null).Total);
            lblResto.ForeColor = hayError && numImporte.Value != 0 ? ScriptumTheme.Error : ScriptumTheme.Texto;
        }

        private void FijarMontoRecibido(decimal valor)
        {
            actualizandoMonto = true;
            numMontoRecibido.Value = Math.Clamp(valor, numMontoRecibido.Minimum, numMontoRecibido.Maximum);
            actualizandoMonto = false;
        }

        private static string Moneda(decimal valor) => $"${valor:N2}";

        private async Task GestionarMediosPagoAsync()
        {
            using (var frm = new FrmMetodosPago())
                frm.ShowDialog(this);

            try { await CargarMetodosPagoAsync(); }
            catch (Exception ex) { MostrarError("No se pudieron recargar los medios de pago.", ex); }
        }

        #endregion

        #region Registrar, imprimir, cancelar

        /// <summary>Validaciones de pantalla. Las mismas reglas se vuelven a verificar en el servicio contra la base.</summary>
        private bool ValidarAntesDeRegistrar()
        {
            if (dgvCarrito.IsCurrentCellInEditMode && !dgvCarrito.EndEdit())
                return false;

            if (carrito.Count == 0)
                return Avisar("Agregue al menos un libro a la venta.", txtBuscar);

            // Aviso temprano (la regla real la aplica FacadeVentas dentro de la transacción de la venta).
            if (caja == null)
                return Avisar("No hay una caja abierta: no se pueden registrar ventas. Abrila desde Ventas (botón \"Abrir caja\").", txtBuscar);

            if (clienteActual == null)
                return Avisar("Seleccione un cliente o use \"Consumidor final\".", cbCliente);

            if (MetodoSeleccionado == null)
                return Avisar("Seleccione un medio de pago.", cbMetodoPago);

            var excedida = carrito.FirstOrDefault(l => l.Cantidad > l.StockMaximo);
            if (excedida != null)
                return Avisar($"La cantidad de '{excedida.Producto}' supera el stock disponible ({excedida.StockMaximo}).", dgvCarrito);

            Recalcular();
            if (calculo.ErrorPagos != null)
                return Avisar(calculo.ErrorPagos, numImporte);
            if (SeFia && clienteActual.EsConsumidorFinal)
                return Avisar(EstadoCuenta.FaltaCliente, cbCliente);
            if (SeFia && cuenta?.ClienteId == clienteActual.Cliente.CLIDTO_ID && cuenta.MotivoRechazo(ParteFiada(calculo)) is string rechazo)
                return Avisar(rechazo, cbMetodoPago);
            if (calculo.PagoInsuficiente)
                return Avisar($"El monto recibido ({Moneda(numMontoRecibido.Value)}) no cubre {(dividido ? "la parte en efectivo" : "el total")} " +
                              $"({Moneda(ParteEfectivo(calculo))}).", numMontoRecibido);

            return true;

            bool Avisar(string mensaje, Control foco)
            {
                MessageBox.Show(mensaje, "Revise la venta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                foco.Focus();
                return false;
            }
        }

        private async Task RegistrarVentaAsync()
        {
            // Guard contra doble clic / doble F5: el botón se deshabilita, pero el flag cubre también el atajo.
            if (procesando || !ValidarAntesDeRegistrar()) return;

            var cliente = clienteActual!;
            var pagos = Pagos;
            var resumen = calculo;

            var confirmacion = MessageBox.Show(
                $"Cliente: {cliente}\n" +
                (dividido ? string.Concat(resumen.Pagos.Select(p => $"{p.Metodo.MP_Nombre}: {Moneda(p.Importe)}\n"))
                    : $"Medio de pago: {pagos[0].Metodo.MP_Nombre}\n") +
                $"Artículos: {carrito.Sum(l => l.Cantidad)}\n\n" +
                $"TOTAL: {Moneda(resumen.Total)}" +
                (EsEfectivo ? $"\n{(dividido ? "Recibido en efectivo" : "Recibido")}: {Moneda(numMontoRecibido.Value)}\nVuelto: {Moneda(resumen.Vuelto)}" : "") +
                (SeFia && cuenta?.ClienteId == cliente.Cliente.CLIDTO_ID
                    ? $"\nSu cuenta corriente queda en: {Moneda(cuenta.Saldo + ParteFiada(resumen))}" : "") +
                "\n\n¿Registrar la venta?",
                "Confirmar venta", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirmacion != DialogResult.Yes) return;

            var solicitud = new SolicitudVenta
            {
                ClienteId = cliente.EsConsumidorFinal ? null : cliente.Cliente.CLIDTO_ID,
                Pagos = pagos.Select(p => new PagoSolicitud(p.Metodo.MP_ID, p.Importe)).ToList(),
                PorcentajeDescuento = numDescuento.Value,
                MontoRecibido = EsEfectivo ? numMontoRecibido.Value : null,
                Items = carrito.Select(l => new ItemVentaSolicitud(l.LibroId, l.Cantidad)).ToList(),
            };

            SetProcesando(true);
            try
            {
                var resultado = await FacadeVentas.Instancia.RegistrarVentaAsync(solicitud, resumen.Total, cts.Token);

                if (!resultado.Exito)
                {
                    await ActualizarTrasRechazoAsync(resultado.Mensaje, pagos.Select(p => p.Metodo).ToList());
                    return;
                }

                ultimaVentaId = resultado.VentaId;
                var final = resultado.Calculo ?? resumen;
                lblUltimaVenta.Text = $"✔ {resultado.Comprobante} registrada · Total {Moneda(final.Total)}" +
                                      (final.Vuelto > 0 ? $" · Vuelto {Moneda(final.Vuelto)}" : "");

                LimpiarVenta();
                await CargarCatalogoAsync();

                var imprimir = MessageBox.Show(
                    $"Venta {resultado.Comprobante} registrada.\n" +
                    (final.Vuelto > 0 ? $"\nVUELTO: {Moneda(final.Vuelto)}\n" : "") +
                    "\n¿Imprimir el ticket?",
                    "Venta registrada", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (imprimir == DialogResult.Yes)
                    await ImprimirUltimoTicketAsync();
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token))
            {
                // El formulario se está cerrando.
            }
            catch (Exception ex)
            {
                MostrarError("No se pudo registrar la venta. No se guardó ningún cambio; puede reintentar.", ex);
            }
            finally
            {
                SetProcesando(false);
                txtBuscar.Focus();
            }
        }

        /// <summary>
        /// La venta fue rechazada: trae precios, stock, medios y caja actuales, los aplica al carrito y recién entonces
        /// avisa, con la lista de lo que cambió. Se conservan los importes que escribió el cajero; la división del pago, sólo
        /// si los dos medios siguen disponibles.
        /// </summary>
        private async Task ActualizarTrasRechazoAsync(string mensaje, IReadOnlyList<MetodoPago> mediosAnteriores)
        {
            var preciosAnteriores = carrito.Select(l => new PrecioCarrito(l.LibroId, l.Titulo, l.PrecioUnitario)).ToList();
            decimal? recibido = montoRecibidoEditado ? numMontoRecibido.Value : null;
            var cambios = new List<string>();
            try
            {
                await CargarCatalogoAsync();
                await CargarMetodosPagoAsync();
                OlvidarCuenta();           // por si la rechazó por el límite
                await CargarCajaAsync();   // por si la rechazó porque otro puesto cerró la caja

                cambios.AddRange(CambiosVenta.DeLibros(preciosAnteriores, catalogo));
                cambios.AddRange(mediosAnteriores.Select(m => CambiosVenta.DelMedio(m, medios)).OfType<string>());
                if (mediosAnteriores.Count > 1 && !dividido)
                    cambios.Add("Se quitó la división del pago: elegí de nuevo cómo se paga");

                // Un libro dado de baja conserva su precio; quedó con StockMaximo 0 y la validación no deja cobrarlo.
                var precios = catalogo.ToDictionary(l => l.Id, l => l.Precio);
                foreach (var linea in carrito)
                    linea.PrecioUnitario = precios.GetValueOrDefault(linea.LibroId, linea.PrecioUnitario);
                carrito.ResetBindings();

                if (recibido is decimal monto && Pagos.Select(p => p.Metodo.MP_ID).SequenceEqual(mediosAnteriores.Select(m => m.MP_ID)))
                {
                    FijarMontoRecibido(monto);
                    montoRecibidoEditado = true;
                }
                Recalcular();
            }
            catch (Exception ex) when (!ManejadorErrores.EsCancelacion(ex, cts.Token))
            {
                // El motivo del rechazo se informa igual.
                MostrarError("No se pudieron actualizar los datos de la venta.", ex);
            }

            MessageBox.Show(mensaje + (cambios.Count > 0 ? "\n\nQué cambió:\n• " + string.Join("\n• ", cambios) : "") +
                            "\n\nLa venta NO se registró.", "Venta no registrada", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private async Task ImprimirUltimoTicketAsync()
        {
            if (ultimaVentaId is not int id)
            {
                MessageBox.Show("Todavía no se registró ninguna venta en esta sesión.", "Imprimir ticket",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                var ticket = await FacadeVentas.Instancia.GenerarTicketAsync(id, cts.Token);
                if (ticket == null) return;
                using var frmTicket = new FrmTickets(ticket);
                frmTicket.ShowDialog(this);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, cts.Token)) { }
            catch (Exception ex)
            {
                MostrarError("La venta está registrada, pero no se pudo generar el ticket. Puede reimprimirlo desde Gestionar ventas.", ex);
            }
        }

        /// <summary>Esc: descarta la venta en curso (con confirmación si hay algo cargado).</summary>
        private void CancelarVenta()
        {
            if (procesando) return;
            if (carrito.Count > 0 &&
                MessageBox.Show("¿Descartar la venta en curso?", "Cancelar venta", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            LimpiarVenta();
            MostrarEstado("Venta descartada.", esError: false);
        }

        /// <summary>Deja la pantalla lista para la próxima venta.</summary>
        private void LimpiarVenta()
        {
            carrito.Clear();
            libroSeleccionado = null;
            lblSeleccion.Text = string.Empty;
            txtBuscar.Clear();
            numCantidad.Value = 1;
            numDescuento.Value = 0;
            Dividir(false);
            OlvidarCuenta();
            EstablecerCliente(consumidorFinal);
            OcultarSugerencias();
            ActualizarEncabezado();
            Recalcular();
            txtBuscar.Focus();
        }

        /// <summary>Bloquea la pantalla mientras se registra, para evitar doble cobro o cambios a mitad de la operación.</summary>
        private void SetProcesando(bool valor)
        {
            procesando = valor;
            UseWaitCursor = valor;
            panelEncabezado.Enabled = !valor;
            panelCarga.Enabled = !valor;
            dgvCarrito.Enabled = !valor;
            numDescuento.Enabled = !valor && PermisoService.Instancia.TienePermiso("AplicarDescuento");
            cbMetodoPago.Enabled = numImporte.Enabled = cbResto.Enabled = !valor;
            btnDividir.Enabled = !valor && (dividido || (carrito.Count > 0 && medios.Count > 1));
            btnMediosPago.Enabled = !valor;
            btnCancelar.Enabled = !valor;
            btnImprimir.Enabled = !valor && ultimaVentaId != null;
            btnRegistrar.Enabled = !valor && carrito.Count > 0;
            btnRegistrar.Text = valor ? "Registrando..." : "Registrar venta (F5)";
            numMontoRecibido.Enabled = !valor && EsEfectivo;
        }

        #endregion

        #region Atajos de teclado, navegación y cierre

        /// <summary>Atajos globales: funcionan con el foco en cualquier control del formulario.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (procesando)
                return keyData == Keys.Escape || base.ProcessCmdKey(ref msg, keyData);

            switch (keyData)
            {
                case Keys.F2:
                    txtBuscar.Focus();
                    txtBuscar.SelectAll();
                    return true;
                case Keys.F3:
                    cbCliente.Focus();
                    cbCliente.SelectAll();
                    return true;
                case Keys.F4:
                    cbMetodoPago.Focus();
                    cbMetodoPago.DroppedDown = true;
                    return true;
                case Keys.F5:
                    btnRegistrar.PerformClick();
                    return true;
                case Keys.F6:
                    if (numMontoRecibido.Enabled) numMontoRecibido.Focus();
                    return true;
                case Keys.F7:
                    AlternarDivision();
                    return true;
                case Keys.F8:
                    btnImprimir.PerformClick();
                    return true;
                case Keys.Escape:
                    // Esc cierra primero lo "pequeño": sugerencias, edición de celda, combo abierto.
                    if (lstSugerencias.Visible) { OcultarSugerencias(); txtBuscar.Focus(); return true; }
                    if (dgvCarrito.IsCurrentCellInEditMode || cbMetodoPago.DroppedDown || cbResto.DroppedDown || cbCliente.DroppedDown)
                        return base.ProcessCmdKey(ref msg, keyData);
                    CancelarVenta();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // La confirmación de "venta en curso" vive en FormClosing: cubre Volver, el menú lateral y el cierre de sesión.
        private void Volver()
        {
            if (TopLevelControl is FrmMenu principal)
                principal.Navegar<FrmGestionarVentas>();
            else
                Close();
        }

        private void FrmRealizarVenta_FormClosing(object? sender, FormClosingEventArgs e)
        {
            // No se permite cerrar mientras se está registrando una venta.
            if (procesando)
            {
                e.Cancel = true;
                return;
            }
            if (e.CloseReason == CloseReason.UserClosing && carrito.Count > 0 &&
                MessageBox.Show(this, "Hay una venta en curso. ¿Desea descartarla y salir?", "Venta en curso",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
            timerBusqueda.Stop();
            timerReloj.Stop();
            cts.Cancel();
        }

        private void MostrarError(string mensaje, Exception ex) => ManejadorErrores.Mostrar(this, ex, mensaje);

        #endregion
    }
}
