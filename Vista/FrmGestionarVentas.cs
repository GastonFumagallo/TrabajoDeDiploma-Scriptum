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

namespace Vista
{
    /// <summary>
    /// Panel de control y auditoría de ventas: filtros combinables (período, cliente/DNI, comprobante, estado,
    /// medio de pago) resueltos en SQL, métricas del período, paginación, detalle, reimpresión del comprobante,
    /// exportación a CSV, devolución de libros y anulación con reposición de stock.
    ///
    /// Atajos: Enter o doble clic = ver detalle · F5 = refrescar · Ctrl+RePág/AvPág = cambiar de página.
    /// </summary>
    public partial class FrmGestionarVentas : Form
    {
        private const int TamañoPagina = 50;

        private readonly BindingSource bsVentas = new();
        private readonly System.Windows.Forms.Timer timerFiltro = new() { Interval = 300 };

        private int paginaActual = 1;
        private int totalPaginas = 1;
        private bool ocupado;
        private bool inicializando = true;   // evita recargas mientras se arman los combos
        private Font? fuenteAnulada;         // se crea una sola vez (crear una Font por celda pierde recursos GDI)

        // Cada carga cancela la anterior: si el usuario tipea rápido sólo se muestra el último resultado.
        private CancellationTokenSource? ctsCarga;
        private readonly CancellationTokenSource ctsFormulario = new();

        /// <summary>Opción "Todos" del combo de medios de pago.</summary>
        private static readonly MetodoPago TodosLosMedios = new() { MP_ID = 0, MP_Nombre = "Todos" };

        private CajaActivaDTO? cajaActiva;
        private bool puedeAbrirCaja, puedeCerrarCaja;

        public FrmGestionarVentas()
        {
            InitializeComponent();
            ConfigurarGrilla();
            ConfigurarFiltros();
            FilasAdaptables.Activar(this, panelAcciones, AcomodarBotones);
            FilasAdaptables.Activar(this, panelFiltros, AcomodarFiltros);

            btnRealizarVenta.Click += async (_, _) => await NuevaVentaAsync();
            btnCaja.Click += async (_, _) => await AbrirOCerrarCajaAsync();
            btnMovimientosCaja.Click += async (_, _) => await VerMovimientosCajaAsync();
            btnHistorialCajas.Click += (_, _) => { if (TopLevelControl is FrmMenu principal) principal.Navegar<ControlCaja.FrmHistorialCajas>(); };
            btnVerDetalles.Click += async (_, _) => await VerDetalleAsync();
            btnVerTicket.Click += async (_, _) => await ReimprimirAsync();
            btnAnularVenta.Click += async (_, _) => await AnularAsync();
            btnDevolver.Click += async (_, _) => await DevolverAsync();
            btnExportar.Click += async (_, _) => await ExportarAsync();
            btnSalir.Click += (_, _) => Salir();
            btnPaginaAnterior.Click += (_, _) => CambiarPagina(-1);
            btnPaginaSiguiente.Click += (_, _) => CambiarPagina(+1);

            KeyPreview = true;
            KeyDown += FrmGestionarVentas_KeyDown;
            FormClosing += (_, _) => { timerFiltro.Stop(); ctsFormulario.Cancel(); };
            Disposed += (_, _) => { timerFiltro.Dispose(); fuenteAnulada?.Dispose(); ctsFormulario.Dispose(); };
        }

        #region Configuración

        /// <summary>En pantallas angostas los botones y los filtros pasan al renglón siguiente en vez de cortarse.</summary>
        private void AcomodarBotones()
        {
            int Px(int v) => FilasAdaptables.Px(this, v);

            int abajo = FilasAdaptables.Ubicar(panelAcciones, Px(4), 4,
                [btnRealizarVenta], [btnVerDetalles], [btnVerTicket], [btnDevolver], [btnAnularVenta], [btnExportar]);
            abajo = FilasAdaptables.Ubicar(panelAcciones, abajo + Px(4), 4, [btnCaja], [btnMovimientosCaja], [btnHistorialCajas]);
            btnSalir.Top = btnHistorialCajas.Top;
            lblCaja.SetBounds(btnHistorialCajas.Right + Px(8), btnHistorialCajas.Top - Px(2),
                panelAcciones.ClientSize.Width - Px(12) - btnSalir.Width - Px(8) - btnHistorialCajas.Right - Px(8), lblCaja.Height);
            panelAcciones.Height = abajo + Px(6);
        }

        private void AcomodarFiltros()
        {
            int Px(int v) => FilasAdaptables.Px(this, v);

            panelFiltros.Height = Px(8) + FilasAdaptables.Ubicar(panelFiltros, Px(8), 14,
                [chkFechas, dtpDesde, dtpHasta], [lblClienteTitulo, txtFiltrar], [lblComprobanteTitulo, txtComprobante],
                [lblEstadoTitulo, cbEstado], [lblMetodoTitulo, cbMetodoPago], [btnBorrarFiltros]);
        }

        private void ConfigurarGrilla()
        {
            typeof(DataGridView)
                .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?
                .SetValue(dgvVentas, true);

            dgvVentas.DataSource = bsVentas;
            dgvVentas.DataBindingComplete += (_, _) =>
            {
                Ocultar("VENDTO_ID", "Anulada", "MotivoAnulacion", nameof(VentaDTO.TieneDevoluciones), nameof(VentaDTO.DevueltaCompleta));
                Configurar("Comprobante", "Comprobante");
                Configurar("Fecha", "Fecha", "dd/MM/yyyy HH:mm");
                Configurar("MetodoPago", "Medio de pago");
                Configurar("TotalVenta", "Total", "N2", DataGridViewContentAlignment.MiddleRight);
                Configurar(nameof(VentaDTO.Devuelto), "Devuelto", "#,##0.00;-#,##0.00;''", DataGridViewContentAlignment.MiddleRight);
                Configurar("Usuario", "Vendedor");
                if (dgvVentas.Columns["TotalVenta"] is { } total && dgvVentas.Columns[nameof(VentaDTO.Devuelto)] is { } devuelto)
                    devuelto.DisplayIndex = total.DisplayIndex + (devuelto.DisplayIndex > total.DisplayIndex ? 1 : 0);
                Ancho(("Comprobante", 112), ("Fecha", 135), ("Cliente", 130), ("MetodoPago", 128), ("TotalVenta", 90),
                    (nameof(VentaDTO.Devuelto), 90), ("Estado", 135), ("Usuario", 110));
            };

            // Las anuladas se ven tachadas y en gris para distinguirlas de un vistazo.
            dgvVentas.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.CellStyle != null && dgvVentas.Rows[e.RowIndex].DataBoundItem is VentaDTO { Anulada: true })
                {
                    e.CellStyle.ForeColor = Color.Gray;
                    e.CellStyle.Font = fuenteAnulada ??= new Font(dgvVentas.Font, FontStyle.Strikeout);
                }
            };
            dgvVentas.CellToolTipTextNeeded += (_, e) =>
            {
                if (e.RowIndex >= 0 && dgvVentas.Rows[e.RowIndex].DataBoundItem is VentaDTO { Anulada: true } v)
                    e.ToolTipText = $"Anulada: {v.MotivoAnulacion}";
            };

            // SelectionChanged puede llegar antes de que cambie la fila actual: con los dos, los botones no quedan atrasados.
            dgvVentas.SelectionChanged += (_, _) => ActualizarAcciones();
            dgvVentas.CurrentCellChanged += (_, _) => ActualizarAcciones();
            dgvVentas.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await VerDetalleAsync(); };
            dgvVentas.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await VerDetalleAsync();
                }
            };

            void Ocultar(params string[] columnas)
            {
                foreach (var c in columnas)
                    if (dgvVentas.Columns[c] is DataGridViewColumn col) col.Visible = false;
            }
            void Ancho(params (string Columna, float Peso)[] pesos)
            {
                foreach (var (columna, peso) in pesos)
                    if (dgvVentas.Columns[columna] is DataGridViewColumn col) col.FillWeight = peso;
            }
            void Configurar(string columna, string encabezado, string? formato = null,
                DataGridViewContentAlignment? alineacion = null)
            {
                if (dgvVentas.Columns[columna] is not DataGridViewColumn col) return;
                col.HeaderText = encabezado;
                if (formato != null) col.DefaultCellStyle.Format = formato;
                if (alineacion is DataGridViewContentAlignment a) col.DefaultCellStyle.Alignment = a;
            }
        }

        private void ConfigurarFiltros()
        {
            cbEstado.Items.AddRange(new object[] { "Todas", "Completadas", "Anuladas", "Con devoluciones" });   // en el orden de EstadoVentaFiltro
            cbEstado.SelectedIndex = 0;

            // Por defecto, el mes en curso: las métricas tienen sentido sobre un período acotado.
            dtpDesde.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            dtpHasta.Value = DateTime.Today;

            EventHandler recargaInmediata = (_, _) => RecargarDesdePrimeraPagina();
            EventHandler recargaDiferida = (_, _) => ProgramarRecarga();

            cbEstado.SelectedIndexChanged += recargaInmediata;
            cbMetodoPago.SelectedIndexChanged += recargaInmediata;
            chkFechas.CheckedChanged += (_, _) =>
            {
                dtpDesde.Enabled = dtpHasta.Enabled = chkFechas.Checked;
                RecargarDesdePrimeraPagina();
            };
            dtpDesde.ValueChanged += recargaDiferida;
            dtpHasta.ValueChanged += recargaDiferida;
            txtFiltrar.TextChanged += recargaDiferida;
            txtComprobante.TextChanged += recargaDiferida;
            txtComprobante.KeyPress += (_, e) =>
            {
                // Sólo dígitos, guión y las letras de "TK" (acepta "TK-000123").
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && "TtKk-".IndexOf(e.KeyChar) < 0)
                    e.Handled = true;
            };
            btnBorrarFiltros.Click += (_, _) => LimpiarFiltros();

            timerFiltro.Tick += (_, _) => { timerFiltro.Stop(); RecargarDesdePrimeraPagina(); };
        }

        private async void FrmGestionarVentas_Load(object sender, EventArgs e)
        {
            AplicarSeguridad();

            try
            {
                var metodos = await ControladoraMetodosPago.Instancia.ObtenerMetodosPagoAsync(soloActivos: false, ctsFormulario.Token);
                cbMetodoPago.DataSource = new[] { TodosLosMedios }.Concat(metodos).ToList();
                cbMetodoPago.DisplayMember = nameof(MetodoPago.MP_Nombre);
                cbMetodoPago.ValueMember = nameof(MetodoPago.MP_ID);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, ctsFormulario.Token)) { return; }
            catch (Exception ex)
            {
                MostrarError("No se pudieron cargar los medios de pago.", ex);
            }

            await ActualizarCajaAsync();
            inicializando = false;
            await CargarVentasAsync();
        }

        private void AplicarSeguridad()
        {
            btnVerTicket.Visible = PermisoService.Instancia.TienePermiso("VerTickets");
            btnRealizarVenta.Visible = PermisoService.Instancia.TienePermiso("RealizarVenta");
            btnVerDetalles.Visible = PermisoService.Instancia.TienePermiso("VerDetalles");
            btnAnularVenta.Visible = PermisoService.Instancia.TienePermiso("AnularVenta");
            btnDevolver.Visible = PermisoService.Instancia.TienePermiso(DevolucionesService.Permiso);
            btnExportar.Visible = PermisoService.Instancia.TienePermiso("ExportarVentas");
            puedeAbrirCaja = PermisoService.Instancia.TienePermiso("AbrirCaja");
            puedeCerrarCaja = PermisoService.Instancia.TienePermiso("CerrarCaja");
            btnCaja.Visible = puedeAbrirCaja || puedeCerrarCaja;
            btnMovimientosCaja.Visible = PermisoService.Instancia.TienePermiso(MovimientosCajaService.Permiso);
            btnHistorialCajas.Visible = PermisoService.Instancia.TienePermiso(CajaService.PermisoHistorial);
        }

        #endregion

        #region Filtros y carga

        /// <summary>Arma el filtro desde la pantalla. Devuelve null y un motivo si algún criterio es inválido.</summary>
        private FiltroVentas? ConstruirFiltro(out string? error)
        {
            error = null;
            var filtro = new FiltroVentas
            {
                Cliente = txtFiltrar.Text.Trim(),
                Estado = (EstadoVentaFiltro)Math.Max(0, cbEstado.SelectedIndex),
                MetodoPagoId = cbMetodoPago.SelectedItem is MetodoPago { MP_ID: > 0 } m ? m.MP_ID : null,
            };

            if (!string.IsNullOrWhiteSpace(txtComprobante.Text))
            {
                filtro.NumeroComprobante = ControladoraVentas.ParsearComprobante(txtComprobante.Text);
                if (filtro.NumeroComprobante == null)
                {
                    error = "El número de comprobante no es válido (ej.: TK-000123 o 123).";
                    return null;
                }
            }

            if (chkFechas.Checked)
            {
                if (dtpDesde.Value.Date > dtpHasta.Value.Date)
                {
                    error = "El período es inválido: \"desde\" es posterior a \"hasta\".";
                    return null;
                }
                filtro.Desde = dtpDesde.Value.Date;
                filtro.Hasta = dtpHasta.Value.Date;
            }
            return filtro;
        }

        /// <summary>El filtro en palabras, para la auditoría.</summary>
        private string DescribirFiltro(FiltroVentas f) => string.Join(" · ", new[]
        {
            f.Desde == null ? "Todas las fechas" : $"{f.Desde:dd/MM/yyyy} a {f.Hasta:dd/MM/yyyy}",
            string.IsNullOrEmpty(f.Cliente) ? null : $"Cliente \"{f.Cliente}\"",
            f.NumeroComprobante == null ? null : $"Comprobante {txtComprobante.Text.Trim()}",
            cbEstado.SelectedIndex > 0 ? cbEstado.Text : null,
            f.MetodoPagoId == null ? null : $"Medio de pago {cbMetodoPago.Text}",
        }.Where(s => s != null));

        private void ProgramarRecarga()
        {
            if (inicializando) return;
            timerFiltro.Stop();
            timerFiltro.Start();
        }

        private async void RecargarDesdePrimeraPagina()
        {
            if (inicializando) return;
            timerFiltro.Stop();
            paginaActual = 1;
            await CargarVentasAsync();
        }

        private async void CambiarPagina(int delta)
        {
            int nueva = Math.Clamp(paginaActual + delta, 1, totalPaginas);
            if (nueva == paginaActual || ocupado) return;
            paginaActual = nueva;
            await CargarVentasAsync();
        }

        private void LimpiarFiltros()
        {
            inicializando = true;   // un solo refresco al final, no uno por control
            txtFiltrar.Clear();
            txtComprobante.Clear();
            cbEstado.SelectedIndex = 0;
            if (cbMetodoPago.Items.Count > 0) cbMetodoPago.SelectedIndex = 0;
            chkFechas.Checked = true;
            dtpDesde.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            dtpHasta.Value = DateTime.Today;
            inicializando = false;
            RecargarDesdePrimeraPagina();
            txtFiltrar.Focus();
        }

        /// <param name="seleccionarVentaId">Si se indica, se re-selecciona esa venta tras recargar (ej. después de anular).</param>
        private async Task CargarVentasAsync(int? seleccionarVentaId = null)
        {
            var filtro = ConstruirFiltro(out string? error);
            if (filtro == null)
            {
                lblResumen.Text = error;
                return;
            }

            ctsCarga?.Cancel();
            ctsCarga = CancellationTokenSource.CreateLinkedTokenSource(ctsFormulario.Token);
            var token = ctsCarga.Token;

            try
            {
                UseWaitCursor = true;
                var pagina = await ControladoraVentas.Instancia.BuscarVentasAsync(filtro, paginaActual, TamañoPagina, token);
                if (token.IsCancellationRequested) return;

                totalPaginas = Math.Max(1, (int)Math.Ceiling(pagina.TotalRegistros / (double)TamañoPagina));
                if (paginaActual > totalPaginas)
                {
                    // Puede pasar si cambió el filtro o se anularon ventas con el filtro "Completadas".
                    paginaActual = totalPaginas;
                    await CargarVentasAsync(seleccionarVentaId);
                    return;
                }

                bsVentas.DataSource = pagina.Ventas;
                MostrarMetricas(pagina.Metricas, filtro.MetodoPagoId != null);
                lblPagina.Text = $"Página {paginaActual} de {totalPaginas}";
                lblResumen.Text = pagina.TotalRegistros == 0
                    ? "No se encontraron ventas con los filtros aplicados."
                    : $"{pagina.TotalRegistros} venta(s) encontradas.";

                if (seleccionarVentaId is int id)
                    SeleccionarVenta(id);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, token))
            {
                // Hubo una carga más nueva o se está cerrando el formulario.
            }
            catch (Exception ex)
            {
                MostrarError("No se pudieron cargar las ventas.", ex);
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    UseWaitCursor = false;
                    ActualizarAcciones();
                }
            }
        }

        /// <summary>Con filtro por medio, de una venta combinada se suma sólo lo cobrado con ese medio.</summary>
        private void MostrarMetricas(MetricasVentas m, bool porMedio)
        {
            // Lo fiado se vendió, pero todavía no se cobró.
            lblRecaudadoTitulo.Text = m.TotalFiado == 0m ? (porMedio ? "Recaudado con este medio" : "Total recaudado")
                : porMedio ? "Vendido con cuenta corriente" : $"Total recaudado (fiado: ${m.TotalFiado:N2})";
            lblPromedioTitulo.Text = porMedio ? "Promedio con este medio" : "Ticket promedio";
            lblRecaudado.Text = $"${m.TotalRecaudado:N2}";
            lblCantidad.Text = m.CantidadCompletadas.ToString("N0");
            lblPromedio.Text = $"${m.TicketPromedio:N2}";
            lblAnuladas.Text = m.CantidadAnuladas.ToString("N0");
        }

        private void SeleccionarVenta(int ventaId)
        {
            foreach (DataGridViewRow fila in dgvVentas.Rows)
            {
                if (fila.DataBoundItem is VentaDTO v && v.VENDTO_ID == ventaId)
                {
                    dgvVentas.CurrentCell = fila.Cells.Cast<DataGridViewCell>().First(c => c.Visible);
                    return;
                }
            }
        }

        #endregion

        #region Acciones sobre la venta seleccionada

        private VentaDTO? VentaSeleccionada => dgvVentas.CurrentRow?.DataBoundItem as VentaDTO;

        /// <summary>Habilita cada acción sólo cuando tiene sentido para la fila seleccionada.</summary>
        private void ActualizarAcciones()
        {
            var venta = VentaSeleccionada;
            bool hay = venta != null && !ocupado;
            btnVerDetalles.Enabled = hay;
            btnVerTicket.Enabled = hay;
            btnAnularVenta.Enabled = hay && !venta!.Anulada && !venta.TieneDevoluciones;
            btnDevolver.Enabled = hay && !venta!.Anulada && !venta.DevueltaCompleta;
            btnExportar.Enabled = !ocupado && bsVentas.Count > 0;
            btnPaginaAnterior.Enabled = !ocupado && paginaActual > 1;
            btnPaginaSiguiente.Enabled = !ocupado && paginaActual < totalPaginas;
        }

        /// <summary>
        /// Abre el punto de venta sólo si hay una caja abierta. Si no la hay, ofrece abrirla (si el usuario puede)
        /// o le avisa que la tiene que abrir un responsable. La venta igual se vuelve a validar en FacadeVentas.
        /// </summary>
        /// <param name="clienteId">Cliente con el que arranca la venta; null = Consumidor Final.</param>
        private async Task NuevaVentaAsync(int? clienteId = null)
        {
            if (!btnRealizarVenta.Visible) return;

            await ActualizarCajaAsync();   // otro puesto pudo abrirla o cerrarla mientras tanto
            if (cajaActiva == null)
            {
                if (!puedeAbrirCaja)
                {
                    MessageBox.Show(this, "No hay una caja abierta. Pedile a un responsable que la abra para poder vender.",
                        "Caja cerrada", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (MessageBox.Show(this, "No hay una caja abierta y no se pueden registrar ventas sin una.\n\n¿Abrir la caja ahora?",
                        "Caja cerrada", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes
                    || !await AbrirCajaAsync())
                    return;
            }

            if (TopLevelControl is FrmMenu principal)
                principal.Navegar<FrmRealizarVenta>(f => f.ClienteInicial = clienteId);
        }

        // ── Caja ──────────────────────────────────────────────────────────────

        private async Task ActualizarCajaAsync()
        {
            if (IsDisposed) return;   // la sesión expiró con un diálogo de caja abierto
            try
            {
                cajaActiva = await CajaService.Instancia.ObtenerCajaActivaAsync(ctsFormulario.Token);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, ctsFormulario.Token)) { return; }
            catch (Exception ex)
            {
                MostrarError("No se pudo consultar el estado de la caja.", ex);
                return;
            }

            if (cajaActiva is { } caja)
            {
                lblCaja.Text = $"● {caja.Descripcion}\nMonto inicial: {caja.MontoInicial:C2}";
                btnCaja.Text = "Cerrar caja";
                btnCaja.Enabled = puedeCerrarCaja;
                btnMovimientosCaja.Enabled = true;
            }
            else
            {
                lblCaja.Text = "○ Caja cerrada: no se pueden registrar ventas hasta abrirla.";
                btnCaja.Text = "Abrir caja";
                btnCaja.Enabled = puedeAbrirCaja;
                btnMovimientosCaja.Enabled = false;
            }
        }

        private async Task AbrirOCerrarCajaAsync()
        {
            await ActualizarCajaAsync();
            if (cajaActiva == null)
                await AbrirCajaAsync();
            else
                await CerrarCajaAsync(cajaActiva.Id);
        }

        private bool abriendoMovimientos;

        private async Task VerMovimientosCajaAsync()
        {
            if (abriendoMovimientos) return;   // un segundo clic mientras se consulta la caja
            abriendoMovimientos = true;
            try
            {
                await ActualizarCajaAsync();   // otro puesto pudo cerrarla mientras tanto
                if (IsDisposed || cajaActiva is not { } caja) return;
                using (var dialogo = new ControlCaja.FrmMovimientosCaja(caja.Id))
                    dialogo.ShowDialog(this);
                await ActualizarCajaAsync();
            }
            finally
            {
                abriendoMovimientos = false;
            }
        }

        /// <returns>true si se abrió la caja.</returns>
        private async Task<bool> AbrirCajaAsync()
        {
            if (!puedeAbrirCaja) return false;
            using var dialogo = new ControlCaja.FrmAperturaCaja();
            var abierta = dialogo.ShowDialog(this) == DialogResult.OK;
            await ActualizarCajaAsync();
            return abierta && cajaActiva != null;
        }

        private async Task CerrarCajaAsync(int cajaId)
        {
            if (!puedeCerrarCaja) return;
            using var dialogo = new ControlCaja.FrmCierreCaja(cajaId);
            if (dialogo.ShowDialog(this) == DialogResult.OK && dialogo.Resultado is { } resultado)
                MessageBox.Show(this, ControlCaja.FrmCierreCaja.Resumir(resultado), "Caja cerrada",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            await ActualizarCajaAsync();
        }

        private async Task VerDetalleAsync()
        {
            if (!btnVerDetalles.Visible) return;
            if (VentaSeleccionada is not VentaDTO venta)
            {
                AvisarSinSeleccion();
                return;
            }

            try
            {
                bool huboCambios;
                using (var detalles = new FrmDetalles(venta))
                {
                    detalles.ShowDialog(this);
                    huboCambios = detalles.HuboCambios;
                }
                if (huboCambios && !IsDisposed) await CargarVentasAsync(venta.VENDTO_ID);
            }
            catch (Exception ex)
            {
                MostrarError("No se pudo abrir el detalle de la venta.", ex);
            }
        }

        /// <summary>Muestra el comprobante, desde donde se reimprime. Si la venta está anulada, el ticket lo indica.</summary>
        private async Task ReimprimirAsync()
        {
            if (VentaSeleccionada is not VentaDTO venta)
            {
                AvisarSinSeleccion();
                return;
            }

            try
            {
                UseWaitCursor = true;
                var ticket = await ControladoraVentas.Instancia.GenerarTicketAsync(venta.VENDTO_ID, ctsFormulario.Token);
                UseWaitCursor = false;
                if (ticket == null)
                {
                    MessageBox.Show("La venta ya no existe.", "Comprobante", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                using var frmTicket = new FrmTickets(ticket);
                frmTicket.ShowDialog(this);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, ctsFormulario.Token)) { }
            catch (Exception ex)
            {
                MostrarError("No se pudo generar el comprobante.", ex);
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private async Task AnularAsync()
        {
            if (ocupado) return;
            if (VentaSeleccionada is not VentaDTO venta)
            {
                AvisarSinSeleccion();
                return;
            }
            if (venta.Anulada)
            {
                MessageBox.Show("La venta ya está anulada.", "Anular venta", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Antes de pedir nada: si hay que devolver efectivo, de qué caja sale (o por qué no se puede).
            VistaPreviaAnulacion previa;
            SetOcupado(true);
            try
            {
                previa = await FacadeVentas.Instancia.PrevisualizarAnulacionAsync(venta.VENDTO_ID, ctsFormulario.Token);
            }
            catch (Exception ex) when (ManejadorErrores.EsCancelacion(ex, ctsFormulario.Token)) { return; }
            catch (Exception ex)
            {
                MostrarError("No se pudo consultar la venta.", ex);
                return;
            }
            finally
            {
                if (!IsDisposed) SetOcupado(false);
            }
            if (previa.Impedimento != null)
            {
                MessageBox.Show(previa.Impedimento, "No se puede anular", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string reintegro = previa.CajaId is int cajaId
                ? $"• Se devuelven {previa.EfectivoAReintegrar:C2} en efectivo de la caja #{cajaId}.\n"
                : "";
            // Si la caja de la venta sigue abierta no hay reintegro que registrar, pero en una combinada hay que nombrar también
            // el efectivo: avisar sólo el otro medio haría pensar que es lo único que se devuelve.
            decimal sinEfectivo = previa.PorOtrosMedios + previa.ACuentaCorriente;
            decimal efectivoMismaCaja = sinEfectivo > 0 && previa.CajaId == null ? venta.TotalVenta - sinEfectivo : 0m;
            if (efectivoMismaCaja > 0)
                reintegro += $"• Se devuelven {efectivoMismaCaja:C2} en efectivo de la caja abierta.\n";
            if (previa.PorOtrosMedios > 0)
                reintegro += $"• Se devuelven {previa.PorOtrosMedios:C2} por {previa.OtrosMedios}, por fuera del sistema.\n";
            if (previa.ACuentaCorriente > 0)
                reintegro += $"• Se descuentan {previa.ACuentaCorriente:C2} de la cuenta corriente del cliente.\n";

            // Paso 1: motivo obligatorio (queda registrado junto con el usuario y la fecha).
            string? motivo = DialogoMotivo.Pedir(this, $"Anular venta {venta.Comprobante}");
            if (motivo == null) return;

            // Paso 2: confirmación explícita con las consecuencias, con "No" como opción por defecto.
            var confirmacion = MessageBox.Show(
                $"Se va a ANULAR la venta {venta.Comprobante}:\n\n" +
                $"   Cliente: {venta.Cliente}\n" +
                $"   Fecha: {venta.Fecha:dd/MM/yyyy HH:mm}\n" +
                $"   Total: ${venta.TotalVenta:N2}\n" +
                $"   Motivo: {motivo}\n\n" +
                "• Las unidades vendidas vuelven al stock.\n" +
                reintegro +
                "• La venta deja de contar en métricas y reportes.\n" +
                "• Queda registrado quién la anuló y por qué.\n" +
                "• Esta acción no se puede deshacer.\n\n" +
                "¿Confirma la anulación?",
                "Confirmar anulación", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (confirmacion != DialogResult.Yes) return;

            SetOcupado(true);
            try
            {
                var resultado = await FacadeVentas.Instancia.AnularVentaAsync(venta.VENDTO_ID, motivo, ctsFormulario.Token);

                if (resultado.Exito)
                    // Se informa lo que pasó, no la vista previa: la caja abierta pudo cambiar mientras se confirmaba.
                    MessageBox.Show($"La venta {venta.Comprobante} fue anulada y el stock fue repuesto." +
                        (resultado.CajaReintegroId is int cajaReintegro
                            ? $"\n\nDevolvé {resultado.EfectivoReintegrado:C2} en efectivo: salen de la caja #{cajaReintegro}."
                            : efectivoMismaCaja > 0 ? $"\n\nDevolvé {efectivoMismaCaja:C2} en efectivo, de la caja abierta." : "") +
                        (resultado.PorOtrosMedios > 0
                            ? $"\n\nDevolvé {resultado.PorOtrosMedios:C2} por {resultado.OtrosMedios}, por fuera del sistema."
                            : "") +
                        (resultado.ACuentaCorriente > 0
                            ? $"\n\nSe descontaron {resultado.ACuentaCorriente:C2} de la cuenta corriente del cliente."
                            : ""), "Venta anulada",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                else
                    MessageBox.Show(resultado.Mensaje, "No se pudo anular", MessageBoxButtons.OK, MessageBoxIcon.Warning);

                await CargarVentasAsync(venta.VENDTO_ID);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, ctsFormulario.Token)) { }
            catch (Exception ex)
            {
                MostrarError("No se pudo anular la venta. No se realizó ningún cambio.", ex);
            }
            finally
            {
                SetOcupado(false);
            }
        }

        /// <summary>
        /// Devolución de parte de la venta: si se puede, abre la pantalla; después informa cuánto devolver, ofrece el
        /// comprobante y, para un cambio, una venta nueva al mismo cliente.
        /// </summary>
        private async Task DevolverAsync()
        {
            if (ocupado) return;
            if (VentaSeleccionada is not VentaDTO venta)
            {
                AvisarSinSeleccion();
                return;
            }

            DevolucionPreparadaDTO datos;
            SetOcupado(true);
            try
            {
                datos = await DevolucionesService.Instancia.PrepararAsync(venta.VENDTO_ID, ctsFormulario.Token);
            }
            catch (Exception ex) when (ManejadorErrores.EsCancelacion(ex, ctsFormulario.Token)) { return; }
            catch (Exception ex)
            {
                MostrarError("No se pudo consultar la venta.", ex);
                return;
            }
            finally
            {
                if (!IsDisposed) SetOcupado(false);
            }
            if (datos.Impedimento != null)
            {
                MessageBox.Show(this, datos.Impedimento, "No se puede devolver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ResultadoDevolucion? resultado;
            using (var dialogo = new FrmDevolucion(datos))
            {
                dialogo.ShowDialog(this);
                resultado = dialogo.Resultado;
            }
            if (IsDisposed) return;
            await CargarVentasAsync(venta.VENDTO_ID);   // aunque se cancele: pudo cambiar desde otro puesto
            if (resultado == null || IsDisposed) return;

            string reintegro = resultado.Total == 0 ? "No hay dinero para devolver."
                : string.Join("\n", resultado.Reintegros.Select(r => r.EsEfectivo
                    ? $"Devolvé {r.Monto:C2} en efectivo: salen de la caja #{resultado.CajaId}."
                    : r.EsCuentaCorriente ? $"Se descontaron {r.Monto:C2} de la cuenta corriente del cliente."
                    : $"Devolvé {r.Monto:C2} por {r.Medio}: se hace por fuera del sistema."));
            if (MessageBox.Show(this, $"La devolución {resultado.Comprobante} quedó registrada.\n\n{reintegro}\n\n¿Ver el comprobante para imprimirlo?",
                    "Devolución registrada", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                await FrmDetalles.MostrarComprobanteAsync(this, resultado.DevolucionId);

            if (!IsDisposed && btnRealizarVenta.Visible &&
                MessageBox.Show(this, "¿Registrar una venta nueva para el mismo cliente?", "Cambio de libro",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                await NuevaVentaAsync(datos.ClienteId);
        }

        /// <summary>Exporta a CSV todas las ventas que cumplen el filtro actual (no sólo la página visible).</summary>
        private async Task ExportarAsync()
        {
            var filtro = ConstruirFiltro(out string? error);
            if (ocupado) return;
            if (filtro == null)
            {
                MessageBox.Show(error, "Filtros inválidos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string descripcion = DescribirFiltro(filtro);
            using var dialogo = new SaveFileDialog
            {
                Filter = "Archivo CSV (Excel)|*.csv",
                FileName = $"Ventas_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            };
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;

            SetOcupado(true);
            try
            {
                var todas = await ControladoraVentas.Instancia.BuscarVentasAsync(filtro, 1, null, ctsFormulario.Token);

                var sb = new StringBuilder();
                sb.AppendLine("Comprobante;Fecha;Cliente;Medio de pago;Total;Devuelto;Estado;Vendedor;Motivo anulación");
                foreach (var v in todas.Ventas)
                {
                    sb.AppendLine(string.Join(";",
                        v.Comprobante,
                        v.Fecha.ToString("dd/MM/yyyy HH:mm"),
                        Csv(v.Cliente),
                        Csv(v.MetodoPago),
                        v.TotalVenta.ToString("0.00"),
                        v.Devuelto.ToString("0.00"),
                        v.Estado,
                        Csv(v.Usuario),
                        Csv(v.MotivoAnulacion)));
                }
                var m = todas.Metricas;
                sb.AppendLine();
                if (filtro.MetodoPagoId != null)
                    sb.AppendLine("Los totales suman sólo lo cobrado con el medio de pago del filtro");
                sb.AppendLine($"Total vendido;{m.TotalVendido:0.00}");
                sb.AppendLine($"Total devuelto;{m.TotalDevuelto:0.00}");
                sb.AppendLine($"Total recaudado;{m.TotalRecaudado:0.00}");
                sb.AppendLine($"De lo recaudado, fiado;{m.TotalFiado:0.00}");
                sb.AppendLine($"Ventas completadas;{m.CantidadCompletadas}");
                sb.AppendLine($"Ticket promedio;{m.TicketPromedio:0.00}");
                sb.AppendLine($"Ventas anuladas;{m.CantidadAnuladas}");

                // UTF-8 con BOM y separador ';' para que Excel en español lo abra bien con doble clic.
                await File.WriteAllTextAsync(dialogo.FileName, sb.ToString(), new UTF8Encoding(true), ctsFormulario.Token);
                await RegistroSalidas.ExportadoAsync("Ventas", todas.Ventas.Count, dialogo.FileName, descripcion);
                MessageBox.Show($"Se exportaron {todas.Ventas.Count} venta(s).", "Exportación completa",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, ctsFormulario.Token)) { }
            catch (IOException ex)
            {
                MostrarError("No se pudo escribir el archivo. ¿Está abierto en Excel?", ex);
            }
            catch (Exception ex)
            {
                MostrarError("No se pudo exportar el listado.", ex);
            }
            finally
            {
                SetOcupado(false);
            }

            static string Csv(string? valor) =>
                string.IsNullOrEmpty(valor) ? "" : "\"" + valor.Replace("\"", "\"\"") + "\"";
        }

        #endregion

        #region Navegación y utilidades

        private void Salir()
        {
            if (TopLevelControl is FrmMenu principal)
                principal.MostrarInicio();   // cierra y libera esta sección
            else
                Close();
        }

        private async void FrmGestionarVentas_KeyDown(object? sender, KeyEventArgs e)
        {
            if (ocupado) return;
            switch (e.KeyCode)
            {
                case Keys.F5:
                    e.Handled = true;
                    await CargarVentasAsync(VentaSeleccionada?.VENDTO_ID);
                    break;
                case Keys.PageDown when e.Control:
                    e.Handled = true;
                    CambiarPagina(+1);
                    break;
                case Keys.PageUp when e.Control:
                    e.Handled = true;
                    CambiarPagina(-1);
                    break;
            }
        }

        /// <summary>Bloquea las acciones mientras se anula o exporta, para evitar operaciones duplicadas.</summary>
        private void SetOcupado(bool valor)
        {
            ocupado = valor;
            UseWaitCursor = valor;
            panelFiltros.Enabled = !valor;
            dgvVentas.Enabled = !valor;
            ActualizarAcciones();
        }

        private void AvisarSinSeleccion() =>
            MessageBox.Show("Seleccioná una venta.", "Sin selección", MessageBoxButtons.OK, MessageBoxIcon.Information);

        private void MostrarError(string mensaje, Exception ex) => ManejadorErrores.Mostrar(this, ex, mensaje);

        #endregion
    }
}
