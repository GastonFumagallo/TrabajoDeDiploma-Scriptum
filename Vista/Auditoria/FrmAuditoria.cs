using Controladora;
using Modelo;
using Servicios;
using Vista.Comun;

namespace Vista.Auditoria
{
    /// <summary>
    /// Reportes de auditoría (sección embebida en el menú): trazabilidad de libros, de clientes y proveedores,
    /// de usuarios y permisos, inicios y cierres de sesión y eventos de seguridad. Filtra por período y usuario; cada pestaña agrega su propio filtro.
    /// Sólo habla con <see cref="AuditoriaService"/>.
    ///
    /// Atajos: F5 = buscar · Enter en una fila de libros, de fichas o de usuarios = ver su historial completo.
    /// </summary>
    public sealed class FrmAuditoria : Form
    {
        private const string Todos = "(Todos)";

        private readonly AuditoriaService servicio = AuditoriaService.Instancia;

        private readonly DateTimePicker dtpDesde = new() { Format = DateTimePickerFormat.Short, Width = 120 };
        private readonly DateTimePicker dtpHasta = new() { Format = DateTimePickerFormat.Short, Width = 120 };
        private readonly ComboBox cbUsuario = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
        private readonly ComboBox cbTipo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
        private readonly Label lblTipo = new() { Text = "Tipo", AutoSize = true, Margin = new Padding(12, 8, 4, 0) };
        private readonly ComboBox cbOperacion = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
        private readonly Label lblOperacion = new() { Text = "Operación", AutoSize = true, Margin = new Padding(12, 8, 4, 0) };
        private readonly TextBox txtLibro = new() { Width = 165 };
        private readonly Label lblLibro = new() { Text = "Libro", AutoSize = true, Margin = new Padding(12, 8, 4, 0) };
        private readonly Button btnBuscar = new() { Text = "Buscar (F5)", AutoSize = true, MinimumSize = new Size(0, 32) };
        private readonly Button btnTrazabilidad = new() { AutoSize = true, MinimumSize = new Size(0, 32) };
        private readonly Button btnExportar = new() { Text = "Exportar a Excel", AutoSize = true, MinimumSize = new Size(0, 32) };
        private readonly Button btnImprimir = new() { Text = "Imprimir", AutoSize = true, MinimumSize = new Size(0, 32) };
        private readonly Button btnVerificar = new() { Text = "Verificar integridad", AutoSize = true, MinimumSize = new Size(0, 32) };
        private readonly Button btnVolver = new() { Text = "Volver", AutoSize = true, MinimumSize = new Size(0, 32) };

        private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvLibros = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvFichas = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvPermisos = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvSesiones = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvEventos = new() { Dock = DockStyle.Fill };
        private readonly Label lblResumen = new() { Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0) };

        private List<string> tiposEvento = new();
        /// <summary>Filtros con que se buscó lo que muestra cada pestaña: los de la pantalla pueden haber cambiado sin volver a buscar.</summary>
        private readonly Dictionary<DataGridView, string> filtrosPorGrilla = new();
        private readonly AutoCompleteStringCollection sugerenciasLibros = new(), sugerenciasFichas = new(), sugerenciasPermisos = new();
        /// <summary>Lo que se escribió en el buscador de cada pestaña, para no aplicar un título a los clientes.</summary>
        private readonly Dictionary<DataGridView, string> textoPorPestaña = new();
        private DataGridView? grillaAnterior;
        private readonly CancellationTokenSource ctsFormulario = new();
        private CancellationTokenSource? ctsCarga;

        public FrmAuditoria()
        {
            Text = "AUDITORÍA";
            Name = nameof(FrmAuditoria);
            ClientSize = new Size(1100, 700);
            ArmarPantalla();
            ConfigurarGrillas();

            dtpDesde.Value = DateTime.Today.AddDays(-30);
            dtpHasta.Value = DateTime.Today;

            btnBuscar.Click += async (_, _) => await BuscarAsync();
            btnExportar.Click += async (_, _) => await ExportarAsync();
            btnImprimir.Click += (_, _) => ImpresorGrilla.Previsualizar(this, GrillaActual, Listado, FiltrosMostrados, Listado, FiltrosMostrados);
            btnTrazabilidad.Click += (_, _) => AbrirTrazabilidad();
            btnVerificar.Click += async (_, _) => await VerificarAsync();
            btnVolver.Click += (_, _) => Volver();
            tabs.SelectedIndexChanged += async (_, _) => { AjustarFiltrosPorPestaña(); await BuscarAsync(); };
            dgvFichas.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AbrirTrazabilidad(); };
            dgvPermisos.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AbrirTrazabilidad(); };
            dgvLibros.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AbrirTrazabilidad(); };
            txtLibro.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await BuscarAsync(); } };

            KeyPreview = true;
            KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.F5) { e.Handled = true; await BuscarAsync(); }
                else if (e.KeyCode == Keys.Enter && (ActiveControl == dgvLibros || ActiveControl == dgvFichas || ActiveControl == dgvPermisos)) { e.Handled = true; AbrirTrazabilidad(); }
            };
            Load += async (_, _) => await InicializarAsync();
            FormClosing += (_, _) => ctsFormulario.Cancel();
            Disposed += (_, _) => { ctsCarga?.Dispose(); ctsFormulario.Dispose(); };
        }

        #region Armado de la pantalla

        private void ArmarPantalla()
        {
            var filtros = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 8, 8, 6) };
            filtros.Controls.AddRange(new Control[]
            {
                Etiqueta("Desde"), dtpDesde, Etiqueta("Hasta"), dtpHasta, Etiqueta("Usuario"), cbUsuario,
                lblTipo, cbTipo, lblOperacion, cbOperacion, lblLibro, txtLibro, btnBuscar,
            });
            btnBuscar.Margin = new Padding(12, 0, 0, 0);

            var acciones = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 6, 8, 6), FlowDirection = FlowDirection.LeftToRight };
            acciones.Controls.AddRange(new Control[] { btnTrazabilidad, btnExportar, btnImprimir, btnVerificar, btnVolver });

            tabs.TabPages.Add(Pestaña("Trazabilidad de libros", dgvLibros));
            tabs.TabPages.Add(Pestaña("Clientes y proveedores", dgvFichas));
            tabs.TabPages.Add(Pestaña("Usuarios y permisos", dgvPermisos));
            tabs.TabPages.Add(Pestaña("Inicios y cierres de sesión", dgvSesiones));
            tabs.TabPages.Add(Pestaña("Eventos de seguridad", dgvEventos));

            Controls.Add(tabs);
            Controls.Add(lblResumen);
            Controls.Add(acciones);
            Controls.Add(filtros);
        }

        private static Label Etiqueta(string texto) => new() { Text = texto, AutoSize = true, Margin = new Padding(12, 8, 4, 0) };

        private static TabPage Pestaña(string titulo, Control contenido)
        {
            var p = new TabPage(titulo) { Padding = new Padding(4) };
            p.Controls.Add(contenido);
            return p;
        }

        private void ConfigurarGrillas()
        {
            GrillaHelper.ConfigurarListado(dgvLibros);
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.Fecha), "Fecha", 95, "dd/MM/yyyy HH:mm");
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.Usuario), "Usuario", 70);
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.Titulo), "Libro", 150);
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.ISBN), "ISBN", 85);
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.Operacion), "Operación", 90);
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.Campo), "Campo", 90);
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.ValorAnterior), "Valor anterior", 130);
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.ValorNuevo), "Valor nuevo", 130);
            GrillaHelper.Columna(dgvLibros, nameof(CambioLibroDTO.Referencia), "Referencia", 70);

            GrillaHelper.ConfigurarListado(dgvFichas);
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.Fecha), "Fecha", 95, "dd/MM/yyyy HH:mm");
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.Usuario), "Usuario", 70);
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.Tipo), "Tipo", 65);
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.Nombre), "Nombre", 150);
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.Documento), "Documento", 85);
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.Operacion), "Operación", 80);
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.Campo), "Campo", 115);
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.ValorAnterior), "Valor anterior", 130);
            GrillaHelper.Columna(dgvFichas, nameof(CambioFichaDTO.ValorNuevo), "Valor nuevo", 130);

            GrillaHelper.ConfigurarListado(dgvPermisos);
            GrillaHelper.Columna(dgvPermisos, nameof(CambioFichaDTO.Fecha), "Fecha", 95, "dd/MM/yyyy HH:mm");
            GrillaHelper.Columna(dgvPermisos, nameof(CambioFichaDTO.Usuario), "Hecho por", 80);
            GrillaHelper.Columna(dgvPermisos, nameof(CambioFichaDTO.Tipo), "Tipo", 60);
            GrillaHelper.Columna(dgvPermisos, nameof(CambioFichaDTO.Nombre), "Usuario o grupo", 130);
            GrillaHelper.Columna(dgvPermisos, nameof(CambioFichaDTO.Operacion), "Operación", 110);
            GrillaHelper.Columna(dgvPermisos, nameof(CambioFichaDTO.Campo), "Campo", 100);
            GrillaHelper.Columna(dgvPermisos, nameof(CambioFichaDTO.ValorAnterior), "Valor anterior", 140);
            GrillaHelper.Columna(dgvPermisos, nameof(CambioFichaDTO.ValorNuevo), "Valor nuevo", 140);

            GrillaHelper.ConfigurarListado(dgvSesiones);
            GrillaHelper.Columna(dgvSesiones, nameof(SesionAuditoriaDTO.Usuario), "Usuario", 90);
            GrillaHelper.Columna(dgvSesiones, nameof(SesionAuditoriaDTO.Inicio), "Inicio de sesión", 110, "dd/MM/yyyy HH:mm:ss");
            GrillaHelper.Columna(dgvSesiones, nameof(SesionAuditoriaDTO.Fin), "Cierre de sesión", 110, "dd/MM/yyyy HH:mm:ss");
            GrillaHelper.Columna(dgvSesiones, nameof(SesionAuditoriaDTO.Duracion), "Duración", 80);
            GrillaHelper.Columna(dgvSesiones, nameof(SesionAuditoriaDTO.Cierre), "Tipo de cierre", 120);

            GrillaHelper.ConfigurarListado(dgvEventos);
            GrillaHelper.Columna(dgvEventos, nameof(EventoSeguridadDTO.Fecha), "Fecha", 100, "dd/MM/yyyy HH:mm:ss");
            GrillaHelper.Columna(dgvEventos, nameof(EventoSeguridadDTO.Evento), "Evento", 110);
            GrillaHelper.Columna(dgvEventos, nameof(EventoSeguridadDTO.Usuario), "Usuario", 80);
            GrillaHelper.Columna(dgvEventos, nameof(EventoSeguridadDTO.Equipo), "Equipo", 80);
            GrillaHelper.Columna(dgvEventos, nameof(EventoSeguridadDTO.Detalle), "Detalle", 260);
            GrillaHelper.Columna(dgvEventos, nameof(EventoSeguridadDTO.Carga), "Carga", 80);
        }

        private DataGridView GrillaActual => tabs.SelectedIndex switch { 1 => dgvFichas, 2 => dgvPermisos, 3 => dgvSesiones, 4 => dgvEventos, _ => dgvLibros };

        private void AjustarFiltrosPorPestaña()
        {
            var grilla = GrillaActual;
            if (grillaAnterior != null) textoPorPestaña[grillaAnterior] = txtLibro.Text;
            grillaAnterior = grilla;
            bool libros = grilla == dgvLibros, fichas = grilla == dgvFichas, permisos = grilla == dgvPermisos, eventos = grilla == dgvEventos;

            lblTipo.Visible = cbTipo.Visible = fichas || permisos;
            var tipos = permisos ? TipoAcceso.Todos : TipoFicha.Todos;
            if ((fichas || permisos) && cbTipo.Tag != tipos) (cbTipo.Tag, cbTipo.DataSource) = (tipos, tipos.Prepend(Todos).ToList());
            lblOperacion.Visible = cbOperacion.Visible = grilla != dgvSesiones;
            lblLibro.Visible = txtLibro.Visible = btnTrazabilidad.Visible = libros || fichas || permisos;
            lblOperacion.Text = eventos ? "Evento" : "Operación";
            lblLibro.Text = fichas ? "Nombre o documento" : permisos ? "Nombre o permiso" : "Libro";
            txtLibro.PlaceholderText = fichas || permisos ? "" : "Título o ISBN";
            txtLibro.Text = textoPorPestaña.GetValueOrDefault(grilla, "");
            txtLibro.AutoCompleteCustomSource = fichas ? sugerenciasFichas : permisos ? sugerenciasPermisos : sugerenciasLibros;
            btnTrazabilidad.Text = fichas ? "Historial de la ficha…" : permisos ? "Historial del usuario o grupo…" : "Trazabilidad del libro…";

            var opciones = new List<string> { Todos };
            opciones.AddRange(eventos ? tiposEvento : fichas ? AuditoriaService.OperacionesFichas : permisos ? AuditoriaService.OperacionesPermisos : AuditoriaService.Operaciones);
            cbOperacion.DataSource = opciones;
        }

        #endregion

        #region Carga

        private async Task InicializarAsync()
        {
            if (!PermisoService.Instancia.TienePermiso(AuditoriaService.PermisoVer))
            {
                btnBuscar.Parent!.Enabled = false;
                tabs.Enabled = false;
                foreach (Control c in btnVolver.Parent!.Controls) c.Enabled = c == btnVolver;
                lblResumen.Text = "No tiene permiso para ver la auditoría.";
                return;
            }
            btnExportar.Visible = PermisoService.Instancia.TienePermiso(AuditoriaService.PermisoExportar);

            try
            {
                var usuarios = await servicio.ObtenerUsuariosAsync(ctsFormulario.Token);
                cbUsuario.DataSource = new[] { Todos }.Concat(usuarios).ToList();
                tiposEvento = await servicio.ObtenerTiposEventoAsync(ctsFormulario.Token);

                // Sugerencias del buscador: títulos e ISBN, nombres y documentos, o usuarios, grupos y permisos, que empiezan con lo escrito.
                sugerenciasLibros.AddRange((await servicio.ObtenerSugerenciasLibrosAsync(ctsFormulario.Token)).ToArray());
                sugerenciasFichas.AddRange((await servicio.ObtenerSugerenciasFichasAsync(ctsFormulario.Token)).ToArray());
                sugerenciasPermisos.AddRange((await servicio.ObtenerSugerenciasPermisosAsync(ctsFormulario.Token)).ToArray());
                txtLibro.AutoCompleteSource = AutoCompleteSource.CustomSource;
                txtLibro.AutoCompleteMode = AutoCompleteMode.Suggest;
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, ctsFormulario.Token)) { return; }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudieron cargar los filtros de auditoría.");
            }
            AjustarFiltrosPorPestaña();
            await BuscarAsync();
        }

        private FiltroAuditoria ArmarFiltro() => new()
        {
            Desde = dtpDesde.Value.Date,
            Hasta = dtpHasta.Value.Date,
            Usuario = cbUsuario.SelectedItem is string u && u != Todos ? u : null,
            Operacion = cbOperacion.Visible && cbOperacion.SelectedItem is string o && o != Todos ? o : null,
            Tipo = (GrillaActual == dgvFichas || GrillaActual == dgvPermisos) && cbTipo.SelectedItem is string t && t != Todos ? t : null,
            Texto = GrillaActual == dgvLibros || GrillaActual == dgvFichas || GrillaActual == dgvPermisos ? txtLibro.Text : null,
        };

        private async Task BuscarAsync()
        {
            if (!PermisoService.Instancia.TienePermiso(AuditoriaService.PermisoVer)) return;
            if (dtpDesde.Value.Date > dtpHasta.Value.Date)
            {
                lblResumen.Text = "La fecha \"desde\" no puede ser posterior a \"hasta\".";
                return;
            }

            ctsCarga?.Cancel();
            ctsCarga?.Dispose();
            ctsCarga = CancellationTokenSource.CreateLinkedTokenSource(ctsFormulario.Token);
            var ct = ctsCarga.Token;
            var filtro = ArmarFiltro();
            var grilla = GrillaActual;
            string pedidos = DescribirFiltros(filtro);
            UseWaitCursor = true;
            try
            {
                int cantidad;
                switch (grilla)
                {
                    case var g when g == dgvFichas:
                        var fichas = await servicio.ObtenerCambiosFichasAsync(filtro, ct);
                        dgvFichas.DataSource = fichas;
                        cantidad = fichas.Count;
                        lblResumen.Text = $"{cantidad} cambios en {fichas.Select(c => (c.Tipo, c.FichaId)).Distinct().Count()} fichas · " +
                                          $"{fichas.Count(c => c.Campo == "Límite de crédito" && c.Operacion != OperacionAuditoriaLibro.Alta)} cambios de límite de crédito";
                        break;
                    case var g when g == dgvPermisos:
                        var accesos = await servicio.ObtenerCambiosPermisosAsync(filtro, ct);
                        dgvPermisos.DataSource = accesos;
                        cantidad = accesos.Count;
                        lblResumen.Text = $"{cantidad} cambios · usuarios: {accesos.Where(c => c.Tipo == TipoAcceso.Usuario).Select(c => c.FichaId).Distinct().Count()} · " +
                                          $"grupos: {accesos.Where(c => c.Tipo == TipoAcceso.Grupo).Select(c => c.FichaId).Distinct().Count()} · " +
                                          $"permisos agregados: {accesos.Count(c => c.Operacion == OperacionAuditoriaPermiso.PermisoAgregado)} · " +
                                          $"quitados: {accesos.Count(c => c.Operacion == OperacionAuditoriaPermiso.PermisoQuitado)}";
                        break;
                    case var g when g == dgvSesiones:
                        var sesiones = await servicio.ObtenerSesionesAsync(filtro, ct);
                        dgvSesiones.DataSource = sesiones;
                        cantidad = sesiones.Count;
                        lblResumen.Text = $"{cantidad} sesiones · {sesiones.Count(s => s.Activa)} activas · " +
                                          $"{sesiones.Count(s => s.Cierre.Contains("Inactividad", StringComparison.OrdinalIgnoreCase) || s.Cierre.Contains("forzado", StringComparison.OrdinalIgnoreCase))} cerradas por inactividad o en forma forzada";
                        break;
                    case var g when g == dgvEventos:
                        var eventos = await servicio.ObtenerEventosAsync(filtro, ct);
                        dgvEventos.DataSource = eventos;
                        cantidad = eventos.Count;
                        lblResumen.Text = $"{cantidad} eventos · {eventos.Count(e => e.Evento == BitacoraSeguridad.LoginFallido)} inicios de sesión fallidos · " +
                                          $"{eventos.Count(e => e.Evento == BitacoraSeguridad.UsuarioBloqueado)} bloqueos";
                        break;
                    default:
                        var cambios = await servicio.ObtenerCambiosLibrosAsync(filtro, ct);
                        dgvLibros.DataSource = cambios;
                        cantidad = cambios.Count;
                        lblResumen.Text = $"{cantidad} cambios en {cambios.Select(c => c.LibroId).Distinct().Count()} libros · " +
                                          $"{cambios.Count(c => c.Campo.StartsWith("Precio"))} cambios de precio";
                        break;
                }
                filtrosPorGrilla[grilla] = pedidos;
                if (cantidad >= filtro.Maximo)
                    lblResumen.Text += $" · se muestran los {filtro.Maximo} más recientes: acote el período";
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, ct)) { }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo cargar la auditoría.");
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        #endregion

        #region Acciones

        private void AbrirTrazabilidad()
        {
            using Form dialogo = GrillaActual.CurrentRow?.DataBoundItem switch
            {
                CambioLibroDTO c => new FrmTrazabilidadLibro(new LibroAuditableDTO { Id = c.LibroId, Texto = c.Titulo }),
                CambioFichaDTO p when GrillaActual == dgvPermisos => new FrmTrazabilidadAcceso(new FichaAuditableDTO { Tipo = p.Tipo, Id = p.FichaId, Texto = $"{p.Tipo}: {p.Nombre}" }),
                CambioFichaDTO f => new FrmTrazabilidadFicha(new FichaAuditableDTO { Tipo = f.Tipo, Id = f.FichaId, Texto = $"{f.Tipo}: {f.Nombre}" }),
                _ => GrillaActual == dgvPermisos ? new FrmTrazabilidadAcceso(null) : GrillaActual == dgvFichas ? new FrmTrazabilidadFicha(null) : new FrmTrazabilidadLibro(null),
            };
            dialogo.ShowDialog(this);
        }

        private async Task ExportarAsync()
        {
            var grilla = GrillaActual;
            if (grilla.Rows.Count == 0)
            {
                MessageBox.Show(this, "No hay datos para exportar.", "Exportar", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var dlg = new SaveFileDialog
            {
                Filter = "Excel (CSV)|*.csv",
                FileName = $"Auditoria_{tabs.SelectedTab!.Text.Replace(' ', '_')}_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var (listado, filtros) = (Listado, FiltrosMostrados);
                int filas = await ExportadorGrilla.ExportarCsvAsync(grilla, dlg.FileName, ctsFormulario.Token);
                await RegistroSalidas.ExportadoAsync(listado, filas, dlg.FileName, filtros);
                MessageBox.Show(this, $"Se exportaron {filas} registros.", "Exportar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo exportar la auditoría.");
            }
        }

        /// <summary>Busca registros cambiados o borrados directamente en la base, en todas las pestañas y sin importar los filtros.</summary>
        private async Task VerificarAsync()
        {
            btnVerificar.Enabled = false;
            UseWaitCursor = true;
            IntegridadAuditoriaDTO resultado;
            try
            {
                var ct = ctsFormulario.Token;
                resultado = await Task.Run(() => IntegridadAuditoria.VerificarAsync(ct), ct);
            }
            catch (Exception cancelada) when (ManejadorErrores.EsCancelacion(cancelada, ctsFormulario.Token)) { return; }
            catch (Exception ex)
            {
                ManejadorErrores.Mostrar(this, ex, "No se pudo verificar la auditoría.");
                return;
            }
            finally
            {
                if (!IsDisposed) (UseWaitCursor, btnVerificar.Enabled) = (false, true);
            }
            if (IsDisposed) return;

            if (resultado.Problemas.Count == 0)
            {
                MessageBox.Show(this, FrmIntegridad.Resumen(resultado) + "\n\n" + FrmIntegridad.Nota(resultado), "Integridad de la auditoría",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var dialogo = new FrmIntegridad(resultado);
            dialogo.ShowDialog(this);
        }

        /// <summary>Nombre de la pestaña actual al imprimir y en la auditoría.</summary>
        private string Listado => "Auditoría — " + tabs.SelectedTab!.Text;
        private string FiltrosMostrados => filtrosPorGrilla.GetValueOrDefault(GrillaActual, "");

        private string DescribirFiltros(FiltroAuditoria f)
        {
            return $"Período {f.Desde:dd/MM/yyyy} a {f.Hasta:dd/MM/yyyy}" +
                   (f.Usuario != null ? $" · Usuario: {f.Usuario}" : "") +
                   (f.Tipo != null ? $" · Tipo: {f.Tipo}" : "") +
                   (f.Operacion != null ? $" · {lblOperacion.Text}: {f.Operacion}" : "") +
                   (!string.IsNullOrWhiteSpace(f.Texto) ? $" · {lblLibro.Text}: {f.Texto}" : "");
        }

        private void Volver()
        {
            if (TopLevelControl is FrmMenu principal)
                principal.MostrarInicio();
            else
                Close();
        }

        #endregion
    }
}
