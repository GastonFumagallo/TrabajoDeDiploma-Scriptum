using Controladora;
using Modelo;
using Modelo.Seguridad;
using Vista.Comun;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Devolución de parte de una venta: qué libros vuelven, cuáles están dañados y cuánto hay que devolver. El importe se
    /// calcula en vivo; las reglas las vuelve a controlar <see cref="DevolucionesService"/> al registrar.
    /// </summary>
    public partial class FrmDevolucion : Form
    {
        /// <summary>Un libro de la venta, con lo que se está cargando.</summary>
        private sealed class Fila(LineaDevolvibleDTO linea)
        {
            public LineaDevolvibleDTO Linea { get; } = linea;
            public string Libro => Linea.Libro;
            public decimal Precio => Linea.PrecioUnitario;
            public int Vendidos => Linea.Vendidos;
            public int YaDevueltos => Linea.YaDevueltos;
            // La grilla avisa y no deja salir de la celda; esto asegura que nunca quede cargado algo imposible.
            private int devolver, danados;
            public int Devolver { get => devolver; set { devolver = Math.Clamp(value, 0, Linea.Pendientes); Danados = danados; } }
            public int Danados { get => danados; set => danados = Math.Clamp(value, 0, devolver); }
        }

        private readonly DevolucionesService servicio = DevolucionesService.Instancia;
        private readonly ValidadorFormulario validador;
        private readonly BindingSource bsLineas = new();
        private readonly DataGridViewColumn colDevolver, colDanados;
        private DevolucionPreparadaDTO datos;
        private List<Fila> filas = new();
        private bool ocupado;
        private bool cerrarAlTerminar;   // pidieron cerrar (el usuario o la expiración de sesión) mientras se guardaba
        private bool saliendo;           // al salir no se exige corregir la celda que se estaba editando

        /// <summary>La devolución registrada (válido cuando el diálogo devuelve OK).</summary>
        public ResultadoDevolucion? Resultado { get; private set; }

        /// <param name="datos">Sin impedimento: quien abre la pantalla lo controla antes.</param>
        public FrmDevolucion(DevolucionPreparadaDTO datos)
        {
            InitializeComponent();
            this.datos = datos;
            Text = $"Devolución de {datos.Comprobante}";
            validador = new ValidadorFormulario(errorProvider).Mapear("Motivo", txtMotivo);
            txtMotivo.MaxLength = DevolucionesService.LargoMotivo;

            GrillaHelper.ConfigurarListado(dgvLibros);
            dgvLibros.ReadOnly = false;
            dgvLibros.SelectionMode = DataGridViewSelectionMode.CellSelect;
            dgvLibros.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            GrillaHelper.Columna(dgvLibros, nameof(Fila.Libro), "Libro", peso: 280);
            GrillaHelper.Columna(dgvLibros, nameof(Fila.Precio), "Precio", peso: 125, formato: "C2", derecha: true);
            GrillaHelper.Columna(dgvLibros, nameof(Fila.Vendidos), "Vendidos", peso: 105, derecha: true);
            GrillaHelper.Columna(dgvLibros, nameof(Fila.YaDevueltos), "Ya devueltos", peso: 135, derecha: true);
            foreach (DataGridViewColumn c in dgvLibros.Columns) c.ReadOnly = true;
            colDevolver = Editable(nameof(Fila.Devolver), "Devolver");
            colDanados = Editable(nameof(Fila.Danados), "Dañados");
            colDanados.ToolTipText = "De los que se devuelven, los que no vuelven al stock.";
            dgvLibros.DataSource = bsLineas;

            dgvLibros.CellValidating += dgvLibros_CellValidating;
            dgvLibros.CellEndEdit += (_, e) =>
            {
                GrillaHelper.LimpiarErrorCelda(dgvLibros, e.RowIndex, e.ColumnIndex);
                dgvLibros.InvalidateRow(e.RowIndex);
                Recalcular();
            };
            dgvLibros.DataError += (_, e) => e.Cancel = true;
            dgvLibros.CellFormatting += (_, e) =>
            {
                // Las únicas que se completan (en CellFormatting: el color de las filas alternas pisa el de la columna).
                if (e.CellStyle != null && (e.ColumnIndex == colDevolver.Index || e.ColumnIndex == colDanados.Index))
                    e.CellStyle.BackColor = ScriptumTheme.AdvertenciaSuave;
            };

            txtMotivo.TextChanged += (_, _) => validador.Limpiar(txtMotivo);
            btnDevolverTodo.Click += (_, _) => DevolverTodo();
            btnRegistrar.Click += async (_, _) => await RegistrarAsync();
            btnCancelar.CausesValidation = false;
            btnCancelar.Click += (_, _) => saliendo = true;
            FormClosing += (_, e) =>
            {
                e.Cancel = ocupado;
                if (!ocupado) return;
                cerrarAlTerminar = true;
                saliendo = false;
            };
            Shown += (_, _) => { if (dgvLibros.Rows.Count > 0) dgvLibros.CurrentCell = dgvLibros.Rows[0].Cells[colDevolver.Index]; };
            Mostrar();

            DataGridViewColumn Editable(string propiedad, string encabezado) =>
                GrillaHelper.Columna(dgvLibros, propiedad, encabezado, peso: 105, derecha: true);
        }

        /// <summary>El cierre (la X, Esc, la expiración de sesión) valida el control activo antes de avisar con FormClosing.</summary>
        protected override void WndProc(ref Message m)
        {
            const int WM_CLOSE = 0x0010;
            if (m.Msg == WM_CLOSE) saliendo = true;
            base.WndProc(ref m);
        }

        /// <summary>La pantalla se cerró mientras había un diálogo encima (por ejemplo, porque expiró la sesión).</summary>
        private bool Cerrandose => IsDisposed || DialogResult != DialogResult.None || Sesion.Instancia.Usuario == null;

        /// <summary>Muestra <see cref="datos"/> y conserva lo ya cargado que siga siendo posible.</summary>
        private void Mostrar()
        {
            var cargado = filas.ToDictionary(f => f.Linea.DetalleId);
            filas = datos.Lineas.Select(l =>
            {
                var antes = cargado.GetValueOrDefault(l.DetalleId);
                return new Fila(l) { Devolver = antes?.Devolver ?? 0, Danados = antes?.Danados ?? 0 };
            }).ToList();
            bsLineas.DataSource = filas;

            lblVenta.Text = $"Cliente: {datos.Cliente}   ·   Venta: {datos.Fecha:dd/MM/yyyy}   ·   {datos.MedioPago}";
            lblMedio.ForeColor = datos.Pagos.All(p => p.EsEfectivo) ? ScriptumTheme.Texto : ScriptumTheme.Advertencia;
            Recalcular();
        }

        private List<ItemDevolucion> Items =>
            filas.Where(f => f.Devolver > 0).Select(f => new ItemDevolucion(f.Linea.DetalleId, f.Devolver, f.Danados)).ToList();

        private void Recalcular()
        {
            var calculo = servicio.Calcular(datos, Items);
            lblLista.Text = calculo.Subtotal.ToString("C2");
            lblAjuste.Text = calculo.Ajuste.ToString("C2");
            lblTotal.Text = calculo.Total.ToString("C2");
            lblMedio.Text = TextoMedio(calculo.Total);
            btnRegistrar.Enabled = !ocupado && Items.Count > 0;
        }

        /// <summary>Por dónde vuelve el dinero. Con dos medios, cuánto por cada uno apenas hay algo para devolver.</summary>
        private string TextoMedio(decimal total)
        {
            if (datos.Pagos.Count > 1 && total > 0)
                return string.Join("   ·   ", servicio.Repartir(datos, total).Select(r => r.EsEfectivo
                    ? $"{r.Monto:C2} en efectivo, de la caja #{datos.CajaId}"
                    : r.EsCuentaCorriente ? $"{r.Monto:C2} se descuentan de su cuenta corriente"
                    : $"{r.Monto:C2} por {r.Medio}, por fuera del sistema")) + ".";
            return datos.Pagos.All(p => p.EsEfectivo)
                ? $"En efectivo, de la caja #{datos.CajaId}."
                : datos.Pagos.All(p => p.EsCuentaCorriente) ? "Se descuenta de su cuenta corriente: no se entrega dinero."
                : datos.Pagos.Count == 1
                    ? $"Por {datos.MedioPago}. El reintegro se hace por fuera del sistema."
                    : "Se reparte en proporción a lo que se pagó con cada medio.";
        }

        private void DevolverTodo()
        {
            if (dgvLibros.IsCurrentCellInEditMode) dgvLibros.CancelEdit();
            foreach (var f in filas) f.Devolver = f.Linea.Pendientes;
            dgvLibros.Invalidate();
            Recalcular();
        }

        private void dgvLibros_CellValidating(object? sender, DataGridViewCellValidatingEventArgs e)
        {
            if (saliendo || !dgvLibros.IsCurrentCellInEditMode || dgvLibros.Rows[e.RowIndex].DataBoundItem is not Fila fila) return;

            int maximo = e.ColumnIndex == colDevolver.Index ? fila.Linea.Pendientes : fila.Devolver;
            string? error =
                !int.TryParse(Convert.ToString(e.FormattedValue), out int valor) || valor < 0 ? "Escribí un número entero, 0 o mayor."
                : valor <= maximo ? null
                : e.ColumnIndex == colDevolver.Index ? $"De '{fila.Libro}' se pueden devolver {maximo} como máximo."
                : "Los dañados no pueden superar la cantidad que se devuelve.";
            if (error == null) return;
            GrillaHelper.MostrarErrorCelda(dgvLibros, e.RowIndex, e.ColumnIndex, error);
            e.Cancel = true;
        }

        private async Task RegistrarAsync()
        {
            if (ocupado || !Validate()) return;   // confirma la celda en edición, o la marca si no es válida
            var items = Items;
            if (items.Count == 0) return;

            validador.Limpiar();
            validador.Regla(txtMotivo, txtMotivo.Text.Trim().Length < DevolucionesService.LargoMotivoMinimo,
                $"Indicá el motivo (al menos {DevolucionesService.LargoMotivoMinimo} caracteres).");
            validador.EnfocarPrimero();
            if (!validador.EsValido) return;

            decimal total = servicio.Calcular(datos, items).Total;
            int unidades = items.Sum(i => i.Cantidad), danados = items.Sum(i => i.Danados);
            if (MessageBox.Show(this,
                    $"¿Registrar la devolución de {datos.Comprobante}?\n\n" +
                    string.Concat(filas.Where(f => f.Devolver > 0).Select(f =>
                        $"   {f.Devolver} × {f.Libro}{(f.Danados > 0 ? $" ({f.Danados} con daños)" : "")}\n")) +
                    $"\nA devolver: {total:C2}\n" +
                    string.Concat(servicio.Repartir(datos, total).Select(r => r.EsEfectivo
                        ? $"• {r.Monto:C2} salen en efectivo de la caja #{datos.CajaId}.\n"
                        : r.EsCuentaCorriente ? $"• {r.Monto:C2} se descuentan de la cuenta corriente del cliente.\n"
                        : $"• {r.Monto:C2} se devuelven por {r.Medio}, por fuera del sistema.\n")) +
                    (unidades > danados ? $"• Vuelven al stock: {unidades - danados}.\n" : "• Ningún libro vuelve al stock.\n"),
                    "Registrar devolución", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            if (Cerrandose) return;

            Bloquear(true);
            cerrarAlTerminar = false;
            bool actualizar = false;
            ValidacionException? invalido = null;
            try
            {
                Resultado = await servicio.RegistrarAsync(new SolicitudDevolucion(datos.VentaId, datos.CajaId ?? 0, items, txtMotivo.Text, total));
            }
            catch (ValidacionException ex) { invalido = ex; }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo registrar la devolución. No se realizó ningún cambio.");
                actualizar = ex is ReglaNegocioException;   // algo cambió en otro puesto
            }
            finally
            {
                Bloquear(false);
            }

            if (Resultado != null) DialogResult = DialogResult.OK;
            else if (cerrarAlTerminar) Close();
            else if (invalido != null)
            {
                if (validador.MostrarErrores(invalido) is string resto)
                    MessageBox.Show(this, resto, "Revisá los datos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (actualizar) await ActualizarAsync();
        }

        /// <summary>Vuelve a leer la venta después de un rechazo, para que se corrija sobre datos actuales.</summary>
        private async Task ActualizarAsync()
        {
            Bloquear(true);
            DevolucionPreparadaDTO? nuevos = null;
            try
            {
                nuevos = await servicio.PrepararAsync(datos.VentaId);
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo actualizar la venta.");
            }
            finally
            {
                Bloquear(false);
            }
            if (cerrarAlTerminar || nuevos == null) { Close(); return; }
            if (nuevos.Impedimento != null)
            {
                MessageBox.Show(this, nuevos.Impedimento, "No se puede devolver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
                return;
            }
            datos = nuevos;
            Mostrar();
        }

        private void Bloquear(bool valor)
        {
            ocupado = valor;
            UseWaitCursor = valor;
            dgvLibros.Enabled = txtMotivo.Enabled = btnDevolverTodo.Enabled = btnCancelar.Enabled = !valor;
            btnRegistrar.Enabled = !valor && Items.Count > 0;
        }
    }
}
