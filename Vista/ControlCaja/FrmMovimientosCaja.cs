using Controladora;
using Modelo;
using Modelo.Seguridad;
using Vista.Comun;

namespace Vista.ControlCaja
{
    /// <summary>
    /// Ingresos y egresos de una caja. Con la caja abierta permite registrar y anular; con una cerrada (desde el
    /// historial) es de sólo lectura. Los anulados siguen a la vista, tachados.
    /// </summary>
    public partial class FrmMovimientosCaja : Form
    {
        private readonly IMovimientosCajaService servicio = MovimientosCajaService.Instancia;
        private readonly BindingSource bsMovimientos = new();
        private readonly int cajaId;
        private readonly Font fuenteAnulado;
        private MovimientosCajaDTO? datos;
        private bool ocupado;
        private bool cerrarAlTerminar;   // pidieron cerrar (el usuario o la expiración de sesión) mientras se guardaba

        public FrmMovimientosCaja(int cajaId)
        {
            InitializeComponent();
            this.cajaId = cajaId;
            Text = $"Movimientos de caja #{cajaId}";
            fuenteAnulado = new Font(dgvMovimientos.Font, FontStyle.Strikeout);
            Disposed += (_, _) => fuenteAnulado.Dispose();

            GrillaHelper.ConfigurarListado(dgvMovimientos);
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCajaDTO.Fecha), "Fecha", peso: 100, formato: "dd/MM HH:mm");
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCajaDTO.Tipo), "Tipo", peso: 60);
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCajaDTO.Descripcion), "Concepto", peso: 230);
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCajaDTO.ImporteConSigno), "Importe", peso: 95, formato: "C2", derecha: true);
            GrillaHelper.Columna(dgvMovimientos, nameof(MovimientoCajaDTO.Usuario), "Usuario", peso: 85);
            dgvMovimientos.DataSource = bsMovimientos;

            dgvMovimientos.CellFormatting += (_, e) =>
            {
                if (e.CellStyle == null || Fila(e.RowIndex) is not { Anulado: true }) return;
                e.CellStyle.Font = fuenteAnulado;
                e.CellStyle.ForeColor = Color.Gray;
            };
            dgvMovimientos.CellToolTipTextNeeded += (_, e) =>
            {
                if (Fila(e.RowIndex) is { } m)
                    e.ToolTipText = m.Anulado
                        ? $"Anulado el {m.FechaAnulacion:dd/MM/yyyy HH:mm} por {m.UsuarioAnulacion}: {m.MotivoAnulacion}"
                        : m.Descripcion;
            };
            dgvMovimientos.SelectionChanged += (_, _) => ActualizarAcciones();

            btnIngreso.Click += async (_, _) => await RegistrarAsync(TipoMovimientoCaja.Ingreso);
            btnEgreso.Click += async (_, _) => await RegistrarAsync(TipoMovimientoCaja.Egreso);
            btnAnular.Click += async (_, _) => await AnularAsync();
            FormClosing += (_, e) =>
            {
                if (!ocupado) return;
                e.Cancel = true;
                cerrarAlTerminar = true;
            };
            Load += async (_, _) => await CargarAsync();
        }

        private MovimientoCajaDTO? Fila(int indice) =>
            indice >= 0 && indice < dgvMovimientos.Rows.Count ? dgvMovimientos.Rows[indice].DataBoundItem as MovimientoCajaDTO : null;

        /// <summary>
        /// La pantalla se cerró mientras había un diálogo encima (por ejemplo, porque expiró la sesión): no hay que
        /// consultar ni informar nada más.
        /// </summary>
        private bool Cerrandose => IsDisposed || DialogResult != DialogResult.None || Sesion.Instancia.Usuario == null;

        private MovimientoCajaDTO? Seleccionado => dgvMovimientos.CurrentRow?.DataBoundItem as MovimientoCajaDTO;

        private async Task CargarAsync()
        {
            try
            {
                UseWaitCursor = true;
                var nuevos = await servicio.ObtenerAsync(cajaId);
                if (Cerrandose) return;
                datos = nuevos;
                bsMovimientos.DataSource = datos.Movimientos.ToList();
                if (datos.Movimientos.Count > 0)
                    GrillaHelper.Seleccionar<MovimientoCajaDTO>(dgvMovimientos, m => m.Id == datos.Movimientos[^1].Id);

                lblEfectivoTitulo.Text = datos.Abierta ? "Efectivo en caja ahora" : "Efectivo esperado al cerrar";
                lblEfectivo.Text = datos.EfectivoDisponible.ToString("C2");
                var vigentes = datos.Movimientos.Where(m => !m.Anulado).ToList();
                lblResumen.Text = datos.Movimientos.Count == 0
                    ? "Todavía no hay ingresos ni egresos en esta caja."
                    : $"Ingresos {vigentes.Where(m => m.Tipo == TipoMovimientoCaja.Ingreso).Sum(m => m.Importe):C2} · " +
                      $"egresos {vigentes.Where(m => m.Tipo == TipoMovimientoCaja.Egreso).Sum(m => m.Importe):C2}";
                btnIngreso.Visible = btnEgreso.Visible = btnAnular.Visible = datos.Abierta;
                ActualizarAcciones();
            }
            catch (Exception) when (Cerrandose) { }
            catch (AccesoDenegadoException) when (datos is { Abierta: true })
            {
                // La cerraron desde otro puesto y este usuario no puede ver cajas cerradas.
                MessageBox.Show(this, $"La caja #{cajaId} ya se cerró.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudieron cargar los movimientos de la caja.");
                if (datos == null) Close();
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private void ActualizarAcciones() =>
            btnAnular.Enabled = datos is { Abierta: true } && Seleccionado is { Anulado: false };

        private async Task RegistrarAsync(TipoMovimientoCaja tipo)
        {
            if (ocupado || datos is not { Abierta: true }) return;
            using (var dialogo = new FrmMovimientoCaja(cajaId, tipo, datos.EfectivoDisponible))
                dialogo.ShowDialog(this);
            if (!Cerrandose) await CargarAsync();   // aunque se cancele: el saldo pudo cambiar desde otro puesto
        }

        private async Task AnularAsync()
        {
            if (ocupado || Seleccionado is not { Anulado: false } movimiento) return;
            if (DialogoMotivo.Pedir(this, $"Anular {movimiento.Tipo.ToString().ToLower()} de {movimiento.Importe:C2}") is not string motivo) return;
            if (MessageBox.Show(this,
                    $"¿Anular este movimiento?\n\n{movimiento.Tipo} · {movimiento.Descripcion}\n{movimiento.Importe:C2}\n\n" +
                    "Deja de contar en el arqueo, pero sigue a la vista con el motivo. No se puede deshacer.",
                    "Anular movimiento", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            if (Cerrandose) return;

            ocupado = true;
            cerrarAlTerminar = false;
            panelAcciones.Enabled = dgvMovimientos.Enabled = false;
            try
            {
                await servicio.AnularAsync(movimiento.Id, motivo);
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo anular el movimiento.");
            }
            finally
            {
                ocupado = false;
                panelAcciones.Enabled = dgvMovimientos.Enabled = true;
            }
            if (cerrarAlTerminar) Close();
            else await CargarAsync();
        }
    }
}
