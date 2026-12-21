using Controladora;
using Modelo;
using Vista.Comun;

namespace Vista.ControlCaja
{
    /// <summary>
    /// Alta de un ingreso o egreso de efectivo. Las reglas (permiso, saldo, detalle, caja abierta) las aplica
    /// <see cref="MovimientosCajaService"/>. Devuelve <see cref="DialogResult.OK"/> si se registró.
    /// </summary>
    public partial class FrmMovimientoCaja : Form
    {
        private sealed record OpcionConcepto(ConceptoMovimientoCaja Concepto)
        {
            public override string ToString() => ConceptosCaja.Describir(Concepto);
        }

        private readonly IMovimientosCajaService servicio = MovimientosCajaService.Instancia;
        private readonly ValidadorFormulario validador;
        private readonly int cajaId;
        private bool guardando;
        private bool cerrarAlTerminar;   // pidieron cerrar (el usuario o la expiración de sesión) mientras se guardaba

        /// <param name="disponible">Efectivo en la caja al abrir la pantalla: sólo informa, el tope lo pone el servicio.</param>
        public FrmMovimientoCaja(int cajaId, TipoMovimientoCaja tipo, decimal disponible)
        {
            InitializeComponent();
            this.cajaId = cajaId;
            Text = tipo == TipoMovimientoCaja.Ingreso ? "Nuevo ingreso de caja" : "Nuevo egreso de caja";
            lblInfo.Text = $"Caja #{cajaId} · efectivo en caja: {disponible:C2}";

            validador = new ValidadorFormulario(errorProvider)
                .Mapear(nameof(NuevoMovimientoCaja.Concepto), cbConcepto)
                .Mapear(nameof(NuevoMovimientoCaja.Importe), numImporte)
                .Mapear(nameof(NuevoMovimientoCaja.Detalle), txtDetalle);

            txtDetalle.MaxLength = MovimientosCajaService.LargoDetalle;
            cbConcepto.Items.AddRange(ConceptosCaja.De(tipo).Select(c => (object)new OpcionConcepto(c)).ToArray());
            cbConcepto.SelectedIndexChanged += (_, _) =>
            {
                validador.Limpiar();
                lblDetalle.Text = ConceptosCaja.ExigeDetalle(Concepto) ? "Detalle *" : "Detalle (opcional)";
            };
            cbConcepto.SelectedIndex = 0;

            numImporte.Enter += (_, _) => numImporte.Select(0, numImporte.Text.Length);
            numImporte.ValueChanged += (_, _) => validador.Limpiar(numImporte);
            txtDetalle.TextChanged += (_, _) => validador.Limpiar(txtDetalle);
            btnGuardar.Click += async (_, _) => await GuardarAsync();
            FormClosing += (_, e) =>
            {
                if (!guardando) return;
                e.Cancel = true;
                cerrarAlTerminar = true;
            };
        }

        private ConceptoMovimientoCaja Concepto => ((OpcionConcepto)cbConcepto.SelectedItem!).Concepto;

        private async Task GuardarAsync()
        {
            if (guardando) return;
            guardando = true;
            cerrarAlTerminar = false;
            panelDatos.Enabled = false;
            UseWaitCursor = true;

            bool registrado = false;
            ValidacionException? invalido = null;
            try
            {
                // Leer Value confirma lo tipeado aunque todavía no haya salido del control.
                await servicio.RegistrarAsync(new NuevoMovimientoCaja(cajaId, Concepto, numImporte.Value, txtDetalle.Text));
                registrado = true;
            }
            catch (ValidacionException ex)
            {
                invalido = ex;
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo registrar el movimiento.");
            }
            finally
            {
                guardando = false;
                panelDatos.Enabled = true;
                UseWaitCursor = false;
            }

            if (registrado)
                DialogResult = DialogResult.OK;
            else if (cerrarAlTerminar)
                Close();
            else if (invalido != null && validador.MostrarErrores(invalido) is string resto)
                MessageBox.Show(this, resto, "Revise los datos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
