using Controladora;
using Modelo;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Registra lo que paga un cliente de su cuenta corriente. Las reglas las aplica <see cref="CuentaCorrienteService"/>; lo
    /// recibido y el vuelto son una ayuda para el cajero y no se guardan.
    /// </summary>
    public partial class FrmCobroCuenta : Form
    {
        private readonly CuentaCorrienteService servicio = CuentaCorrienteService.Instancia;
        private readonly ValidadorFormulario validador;
        private readonly int cajaId;
        private EstadoCuenta estado;
        private bool recibidoEditado, fijandoRecibido;
        private bool guardando;
        private bool cerrarAlTerminar;   // pidieron cerrar (el usuario o la expiración de sesión) mientras se guardaba

        /// <summary>El cobro registrado, o null si se canceló.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public ResultadoCobro? Resultado { get; private set; }

        public FrmCobroCuenta(EstadoCuenta estado, int cajaId, IReadOnlyList<MetodoPago> medios)
        {
            InitializeComponent();
            this.estado = estado;
            this.cajaId = cajaId;
            validador = new ValidadorFormulario(errorProvider)
                .Mapear(nameof(SolicitudCobro.Importe), numImporte)
                .Mapear(nameof(SolicitudCobro.Observacion), txtObservacion);

            txtObservacion.MaxLength = CobroCuenta.LargoObservacion;
            cbMedio.DisplayMember = nameof(MetodoPago.MP_Nombre);
            cbMedio.Items.AddRange(medios.ToArray<object>());
            cbMedio.SelectedItem = medios.FirstOrDefault(FacadeVentas.Instancia.EsEfectivo) ?? medios.FirstOrDefault();
            MostrarEstado();

            cbMedio.SelectedIndexChanged += (_, _) => MostrarVuelto();
            numImporte.Enter += (_, _) => numImporte.Select(0, numImporte.Text.Length);
            numImporte.ValueChanged += (_, _) => { validador.Limpiar(numImporte); MostrarVuelto(); };
            numRecibido.Enter += (_, _) => numRecibido.Select(0, numRecibido.Text.Length);
            numRecibido.ValueChanged += (_, _) =>
            {
                if (fijandoRecibido) return;
                recibidoEditado = true;
                MostrarVuelto();
            };
            txtObservacion.TextChanged += (_, _) => validador.Limpiar(txtObservacion);
            btnGuardar.Click += async (_, _) => await GuardarAsync();
            FormClosing += (_, e) =>
            {
                if (!guardando) return;
                e.Cancel = true;
                cerrarAlTerminar = true;
            };
        }

        private MetodoPago? Medio => cbMedio.SelectedItem as MetodoPago;

        private void MostrarEstado()
        {
            lblInfo.Text = $"{estado.Cliente} debe {estado.Saldo:C2} · Caja #{cajaId}";
            numImporte.Value = Math.Clamp(estado.Saldo, 0m, numImporte.Maximum);   // lo habitual es cancelar toda la deuda
            MostrarVuelto();
        }

        private void MostrarVuelto()
        {
            bool efectivo = FacadeVentas.Instancia.EsEfectivo(Medio);
            lblRecibido.Visible = numRecibido.Visible = lblVuelto.Visible = efectivo;
            if (!recibidoEditado)
            {
                fijandoRecibido = true;
                numRecibido.Value = numImporte.Value;
                fijandoRecibido = false;
            }
            decimal vuelto = numRecibido.Value - numImporte.Value;
            lblVuelto.Text = vuelto < 0m ? $"Faltan {-vuelto:C2}" : $"Vuelto {vuelto:C2}";
            lblVuelto.ForeColor = vuelto < 0m ? ScriptumTheme.Error : ScriptumTheme.Exito;
        }

        private async Task GuardarAsync()
        {
            if (guardando) return;
            if (Medio is not { } medio)
            {
                MessageBox.Show(this, "No hay ningún medio de pago activo para cobrar.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            // Leer Value confirma lo tipeado aunque todavía no haya salido del control.
            var solicitud = new SolicitudCobro(estado.ClienteId, cajaId, medio.MP_ID, numImporte.Value, txtObservacion.Text, estado.Saldo);
            guardando = true;
            cerrarAlTerminar = false;
            panelDatos.Enabled = false;
            UseWaitCursor = true;

            ValidacionException? invalido = null;
            try
            {
                Resultado = await servicio.RegistrarCobroAsync(solicitud);
            }
            catch (ValidacionException ex)
            {
                invalido = ex;
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo registrar el cobro.");
                await ActualizarEstadoAsync();
            }
            finally
            {
                guardando = false;
                panelDatos.Enabled = true;
                UseWaitCursor = false;
            }

            if (Resultado != null)
                DialogResult = DialogResult.OK;
            else if (cerrarAlTerminar)
                Close();
            else if (invalido != null && validador.MostrarErrores(invalido) is string resto)
                MessageBox.Show(this, resto, "Revise los datos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Tras un rechazo: si otro puesto cambió la deuda, se propone la nueva; si no, queda lo que escribió el cajero.</summary>
        private async Task ActualizarEstadoAsync()
        {
            try
            {
                var actual = await servicio.ObtenerEstadoAsync(estado.ClienteId);
                if (actual.Saldo == estado.Saldo) return;
                estado = actual;
                recibidoEditado = false;
                MostrarEstado();
            }
            catch (Exception) { }   // el motivo del rechazo ya se informó
        }
    }
}
