using Controladora;
using Modelo;
using Modelo.Seguridad;
using Servicios;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Estado de cuenta de un cliente: lo que compró fiado, lo que devolvió y lo que pagó, con el saldo después de cada
    /// movimiento. Desde acá se cobra, se anula un cobro y se reimprime cualquier comprobante.
    /// </summary>
    public partial class FrmCuentaCorriente : Form
    {
        private readonly CuentaCorrienteService servicio = CuentaCorrienteService.Instancia;
        private readonly BindingSource bsRenglones = new();
        private readonly int clienteId;
        private readonly Font fuenteAnulado;
        private ResumenCuenta? resumen;
        private bool ocupado;
        private bool cerrarAlTerminar;   // pidieron cerrar (el usuario o la expiración de sesión) mientras se guardaba

        public FrmCuentaCorriente(int clienteId, string cliente)
        {
            InitializeComponent();
            this.clienteId = clienteId;
            Text = $"Cuenta corriente · {cliente}";
            fuenteAnulado = new Font(dgvRenglones.Font, FontStyle.Strikeout);
            Disposed += (_, _) => fuenteAnulado.Dispose();

            GrillaHelper.ConfigurarListado(dgvRenglones);
            GrillaHelper.Columna(dgvRenglones, nameof(RenglonCuenta.Fecha), "Fecha", peso: 85, formato: "dd/MM/yyyy");
            GrillaHelper.Columna(dgvRenglones, nameof(RenglonCuenta.Comprobante), "Comprobante", peso: 125);
            GrillaHelper.Columna(dgvRenglones, nameof(RenglonCuenta.Detalle), "Detalle", peso: 165);
            GrillaHelper.Columna(dgvRenglones, nameof(RenglonCuenta.Debe), "Debe", peso: 90, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvRenglones, nameof(RenglonCuenta.Pago), "Pagó", peso: 90, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvRenglones, nameof(RenglonCuenta.Saldo), "Saldo", peso: 90, formato: "N2", derecha: true);
            dgvRenglones.DataSource = bsRenglones;

            dgvRenglones.CellFormatting += (_, e) =>
            {
                if (Fila(e.RowIndex) is not { } renglon) return;
                // Cada renglón suma o resta: la otra columna queda vacía en lugar de mostrar un cero.
                if (e.Value is 0m && dgvRenglones.Columns[e.ColumnIndex].DataPropertyName is nameof(RenglonCuenta.Debe) or nameof(RenglonCuenta.Pago))
                {
                    e.Value = "";
                    e.FormattingApplied = true;
                }
                if (e.CellStyle == null || !renglon.Anulado) return;
                e.CellStyle.Font = fuenteAnulado;
                e.CellStyle.ForeColor = Color.Gray;
            };
            dgvRenglones.CellToolTipTextNeeded += (_, e) =>
            {
                if (Fila(e.RowIndex) is { } r) e.ToolTipText = r.Anulado ? $"Anulado: {r.MotivoAnulacion}" : r.Detalle;
            };
            dgvRenglones.SelectionChanged += (_, _) => ActualizarAcciones();
            dgvRenglones.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await VerComprobanteAsync(); };

            btnCobrar.Click += async (_, _) => await CobrarAsync();
            btnComprobante.Click += async (_, _) => await VerComprobanteAsync();
            btnAnular.Click += async (_, _) => await AnularAsync();
            FormClosing += (_, e) =>
            {
                if (!ocupado) return;
                e.Cancel = true;
                cerrarAlTerminar = true;
            };
            Load += async (_, _) => await CargarAsync();
        }

        private RenglonCuenta? Fila(int indice) =>
            indice >= 0 && indice < dgvRenglones.Rows.Count ? dgvRenglones.Rows[indice].DataBoundItem as RenglonCuenta : null;

        private RenglonCuenta? Seleccionado => dgvRenglones.CurrentRow?.DataBoundItem as RenglonCuenta;

        /// <summary>La pantalla se cerró mientras había un diálogo encima (por ejemplo, porque expiró la sesión).</summary>
        private bool Cerrandose => IsDisposed || DialogResult != DialogResult.None || Sesion.Instancia.Usuario == null;

        private async Task CargarAsync()
        {
            try
            {
                UseWaitCursor = true;
                var nuevo = await servicio.ObtenerResumenAsync(clienteId);
                if (Cerrandose) return;
                resumen = nuevo;
                var renglones = resumen.Renglones.ToList();
                bsRenglones.DataSource = renglones;
                if (renglones.Count > 0)   // lo último es lo que se viene a mirar
                    GrillaHelper.Seleccionar<RenglonCuenta>(dgvRenglones, r => ReferenceEquals(r, renglones[^1]));

                var estado = resumen.Estado;
                lblLimite.Text = estado.Limite.ToString("C2");
                lblSaldoTitulo.Text = estado.Saldo < 0m ? "Tiene a favor" : "Debe";
                lblSaldo.Text = Math.Abs(estado.Saldo).ToString("C2");
                lblSaldo.ForeColor = estado.Saldo > 0m ? ScriptumTheme.Error : ScriptumTheme.Exito;
                lblDisponible.Text = Math.Max(0m, estado.Disponible).ToString("C2");
                lblAviso.Text = renglones.Count == 0
                    ? estado.Limite == 0m
                        ? "No tiene cuenta corriente: cargale un límite en su ficha para poder venderle fiado."
                        : "Todavía no compró nada con cuenta corriente."
                    : estado.Disponible < 0m ? $"Debe {-estado.Disponible:C2} más que su límite: no se le puede fiar hasta que pague."
                    : "";
                ActualizarAcciones();
            }
            catch (Exception) when (Cerrandose) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo cargar la cuenta corriente.");
                if (resumen == null) Close();
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private void ActualizarAcciones()
        {
            btnCobrar.Enabled = resumen?.Estado.Saldo > 0m;
            btnComprobante.Enabled = PuedeVerComprobante;
            btnAnular.Enabled = Seleccionado is { PuedeAnular: true };
        }

        /// <summary>El recibo lo ve quien cobra; los comprobantes de ventas y devoluciones piden el mismo permiso que en Ventas.</summary>
        private bool PuedeVerComprobante =>
            Seleccionado is { } r && (r.Tipo == TipoRenglon.Cobro || PermisoService.Instancia.TienePermiso("VerTickets"));

        private async Task CobrarAsync()
        {
            if (ocupado || resumen == null) return;
            ResultadoCobro? cobro;
            try
            {
                var caja = await CajaService.Instancia.ObtenerCajaActivaAsync();
                if (Cerrandose) return;
                if (caja == null)
                {
                    MessageBox.Show(this, "No hay una caja abierta. Abrila desde Ventas para poder cobrar.", Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var medios = await servicio.ObtenerMediosDeCobroAsync();
                if (Cerrandose) return;
                using var dialogo = new FrmCobroCuenta(resumen.Estado, caja.Id, medios);
                dialogo.ShowDialog(this);
                cobro = dialogo.Resultado;
            }
            catch (Exception ex)
            {
                if (!Cerrandose) ManejadorErrores.Mostrar(this, ex, "No se pudo abrir el cobro.");
                return;
            }
            if (Cerrandose) return;
            await CargarAsync();   // aunque se cancele: el saldo pudo cambiar desde otro puesto
            if (cobro == null || Cerrandose) return;

            if (MessageBox.Show(this,
                    $"Cobro {cobro.Comprobante} registrado por {cobro.Importe:C2}.\n" +
                    (cobro.SaldoPosterior == 0m ? "No queda deuda." : $"Queda debiendo {cobro.SaldoPosterior:C2}.") +
                    "\n\n¿Ver el recibo para imprimirlo?",
                    "Cobro registrado", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes && !Cerrandose)
                await MostrarReciboAsync(cobro.CobroId);
        }

        private async Task VerComprobanteAsync()
        {
            if (ocupado || !PuedeVerComprobante || Seleccionado is not { } renglon) return;
            if (renglon.Tipo == TipoRenglon.Cobro)
                await MostrarReciboAsync(renglon.OrigenId);
            else if (renglon.Tipo == TipoRenglon.Devolucion)
                await FrmDetalles.MostrarComprobanteAsync(this, renglon.OrigenId);
            else
                await MostrarAsync(async () => await ControladoraVentas.Instancia.GenerarTicketAsync(renglon.OrigenId) is { } t ? new FrmTickets(t) : null);
        }

        private Task MostrarReciboAsync(int cobroId) =>
            MostrarAsync(async () => await servicio.GenerarReciboAsync(cobroId) is { } r ? new FrmTickets(r) : null);

        private async Task MostrarAsync(Func<Task<FrmTickets?>> crear)
        {
            try
            {
                using var ticket = await crear();
                if (ticket != null && !Cerrandose) ticket.ShowDialog(this);
            }
            catch (Exception ex)
            {
                if (!Cerrandose) ManejadorErrores.Mostrar(this, ex, "No se pudo generar el comprobante.");
            }
        }

        private async Task AnularAsync()
        {
            if (ocupado || Seleccionado is not { PuedeAnular: true } cobro) return;
            if (DialogoMotivo.Pedir(this, $"Anular cobro {cobro.Comprobante}") is not string motivo) return;
            if (MessageBox.Show(this,
                    $"¿Anular el cobro {cobro.Comprobante} por {cobro.Pago:C2}?\n\n" +
                    "• La deuda vuelve a subir por ese importe.\n" +
                    "• Deja de contar en el arqueo de la caja.\n" +
                    "• Sigue a la vista, con el motivo. No se puede deshacer.",
                    "Anular cobro", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            if (Cerrandose) return;

            ocupado = true;
            cerrarAlTerminar = false;
            panelAcciones.Enabled = dgvRenglones.Enabled = false;
            try
            {
                await servicio.AnularCobroAsync(cobro.OrigenId, motivo);
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo anular el cobro.");
            }
            finally
            {
                ocupado = false;
                panelAcciones.Enabled = dgvRenglones.Enabled = true;
            }
            if (cerrarAlTerminar) Close();
            else await CargarAsync();
        }
    }
}
