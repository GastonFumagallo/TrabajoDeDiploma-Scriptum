using Controladora;
using Modelo;
using Vista.Comun;

namespace Vista
{
    /// <summary>
    /// Gestión de medios de pago: alta, edición del porcentaje de ajuste y activación. Las reglas (permiso, nombre
    /// único, tipo fijo si ya se usó para cobrar, siempre uno activo) las aplica <see cref="ControladoraMetodosPago"/>.
    /// </summary>
    public partial class FrmMetodosPago : Form
    {
        private sealed record OpcionTipo(TipoMedioPago Tipo)
        {
            public override string ToString() => MetodoPagoListadoDTO.Describir(Tipo);
        }

        private const decimal ImporteEjemplo = 10_000m;

        private readonly ControladoraMetodosPago servicio = ControladoraMetodosPago.Instancia;
        private readonly ValidadorFormulario validador;
        private readonly BindingSource bsMedios = new();
        private MetodoPagoListadoDTO? editando;   // null = alta
        private bool ocupado;
        private bool cerrarAlTerminar;   // pidieron cerrar (el usuario o la expiración de sesión) mientras se guardaba
        private bool cargando;

        public FrmMetodosPago()
        {
            InitializeComponent();

            validador = new ValidadorFormulario(errorProvider)
                .Mapear(nameof(MetodoPagoEdicionDTO.Nombre), txtNombre)
                .Mapear(nameof(MetodoPagoEdicionDTO.Tipo), cbTipo)
                .Mapear(nameof(MetodoPagoEdicionDTO.PorcentajeAjuste), numAjuste);

            GrillaHelper.ConfigurarListado(dgvMedios);
            GrillaHelper.Columna(dgvMedios, nameof(MetodoPagoListadoDTO.Nombre), "Nombre", peso: 170);
            GrillaHelper.Columna(dgvMedios, nameof(MetodoPagoListadoDTO.TipoDescripcion), "Tipo", peso: 100);
            GrillaHelper.Columna(dgvMedios, nameof(MetodoPagoListadoDTO.PorcentajeAjuste), "Ajuste", peso: 80,
                formato: "+0.00' %';-0.00' %';0.00' %'", derecha: true);
            GrillaHelper.Columna(dgvMedios, nameof(MetodoPagoListadoDTO.Estado), "Estado", peso: 80);
            dgvMedios.DataSource = bsMedios;

            txtNombre.MaxLength = MetodoPago.LargoNombre;
            numAjuste.Minimum = MetodoPago.AjusteMinimo;
            numAjuste.Maximum = MetodoPago.AjusteMaximo;
            cbTipo.Items.AddRange(new object[]
            {
                new OpcionTipo(TipoMedioPago.Efectivo), new OpcionTipo(TipoMedioPago.Debito), new OpcionTipo(TipoMedioPago.Credito),
                new OpcionTipo(TipoMedioPago.Transferencia), new OpcionTipo(TipoMedioPago.Otro),
            });

            dgvMedios.SelectionChanged += (_, _) =>
            {
                if (!cargando && dgvMedios.CurrentRow?.DataBoundItem is MetodoPagoListadoDTO medio) Editar(medio);
            };
            txtNombre.TextChanged += (_, _) => validador.Limpiar(txtNombre);
            numAjuste.ValueChanged += (_, _) => { validador.Limpiar(numAjuste); MostrarEjemplo(); };
            numAjuste.TextChanged += (_, _) => MostrarEjemplo();   // en vivo, mientras se tipea
            btnNuevo.Click += (_, _) => { Editar(null); txtNombre.Focus(); };
            btnGuardar.Click += async (_, _) => await GuardarAsync();
            btnEstado.Click += async (_, _) => await CambiarEstadoAsync();
            FormClosing += (_, e) =>
            {
                if (!ocupado) return;
                e.Cancel = true;
                cerrarAlTerminar = true;
            };
            Load += async (_, _) => await CargarAsync();
        }

        private async Task CargarAsync(int? seleccionarId = null)
        {
            try
            {
                UseWaitCursor = true;
                var medios = await servicio.ObtenerParaGestionAsync();
                if (IsDisposed) return;
                cargando = true;
                bsMedios.DataSource = medios;
                if (seleccionarId is int id)
                    GrillaHelper.Seleccionar<MetodoPagoListadoDTO>(dgvMedios, m => m.Id == id);
                cargando = false;
                Editar(dgvMedios.CurrentRow?.DataBoundItem as MetodoPagoListadoDTO);
            }
            catch (Exception) when (IsDisposed) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudieron cargar los medios de pago.");
            }
            finally
            {
                cargando = false;
                UseWaitCursor = false;
            }
        }

        private void Editar(MetodoPagoListadoDTO? medio)
        {
            editando = medio;
            validador.Limpiar();
            txtNombre.Text = medio?.Nombre ?? "";
            // Cuenta corriente es un medio único que ya viene creado: sólo se ofrece al editarlo.
            var fiado = new OpcionTipo(TipoMedioPago.CuentaCorriente);
            bool esFiado = medio?.Tipo == TipoMedioPago.CuentaCorriente;
            cbTipo.Items.Remove(fiado);
            if (esFiado) cbTipo.Items.Add(fiado);
            cbTipo.SelectedItem = new OpcionTipo(medio?.Tipo ?? TipoMedioPago.Otro);
            cbTipo.Enabled = !esFiado && medio is not { EnUso: true };
            numAjuste.Value = medio?.PorcentajeAjuste ?? 0m;
            lblTitulo.Text = medio == null ? "Nuevo medio de pago" : $"Editar: {medio.Nombre}";
            lblAyuda.Text = esFiado ? "Es el medio para vender fiado: su tipo no se puede cambiar." : medio is { EnUso: true } ? "El tipo no se puede cambiar porque ya se usó para cobrar." : "";
            btnEstado.Enabled = medio != null;
            btnEstado.Text = medio is { Activo: false } ? "Activar" : "Desactivar";
            MostrarEjemplo();
        }

        /// <summary>Lo tipeado aunque todavía no se haya confirmado en el control.</summary>
        private decimal AjusteTipeado =>
            decimal.TryParse(numAjuste.Text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.CurrentCulture, out var valor)
                ? Math.Clamp(valor, numAjuste.Minimum, numAjuste.Maximum)
                : numAjuste.Value;

        private void MostrarEjemplo()
        {
            var total = FacadeVentas.Instancia.CalcularVenta(ImporteEjemplo, 0m,
                new MetodoPago { MP_PorcentajeAjuste = AjusteTipeado }, null).Total;
            lblEjemplo.Text = $"Sobre {ImporteEjemplo:C2} se cobran {total:C2}";
        }

        private async Task GuardarAsync()
        {
            if (ocupado) return;
            _ = numAjuste.Value;   // confirma lo tipeado
            await EjecutarAsync("No se pudo guardar el medio de pago.", async () => await servicio.GuardarAsync(new MetodoPagoEdicionDTO
            {
                Id = editando?.Id,
                Nombre = txtNombre.Text,
                Tipo = (cbTipo.SelectedItem as OpcionTipo)?.Tipo ?? TipoMedioPago.Otro,
                PorcentajeAjuste = numAjuste.Value,
            }));
        }

        private async Task CambiarEstadoAsync()
        {
            if (ocupado || editando is not { } medio) return;
            if (medio.Activo && MessageBox.Show(this, $"¿Desactivar \"{medio.Nombre}\"? No se va a poder usar para cobrar hasta activarlo de nuevo.",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            await EjecutarAsync("No se pudo cambiar el estado del medio de pago.", async () =>
            {
                await servicio.CambiarEstadoAsync(medio.Id, !medio.Activo);
                return medio.Id;
            });
        }

        /// <summary>Ejecuta la operación con la pantalla bloqueada y recarga la lista en el medio que devuelve.</summary>
        private async Task EjecutarAsync(string mensajeError, Func<Task<int>> operacion)
        {
            ocupado = true;
            cerrarAlTerminar = false;
            panelEdicion.Enabled = dgvMedios.Enabled = false;
            int? guardado = null;
            ValidacionException? invalido = null;
            try
            {
                guardado = await operacion();
            }
            catch (ValidacionException ex)
            {
                invalido = ex;
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, mensajeError);
            }
            finally
            {
                ocupado = false;
                panelEdicion.Enabled = dgvMedios.Enabled = true;
            }

            if (invalido != null && validador.MostrarErrores(invalido) is string resto)
                MessageBox.Show(this, resto, "Revise los datos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (cerrarAlTerminar)
                Close();
            else if (guardado != null)
                await CargarAsync(guardado);
        }
    }
}
