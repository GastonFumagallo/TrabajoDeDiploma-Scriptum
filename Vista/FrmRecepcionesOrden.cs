using Modelo;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Vista.Comun;
using Vista.Inventario;
using Vista.Theme;

namespace Vista
{
    /// <summary>
    /// Entregas de una orden de reposición: arriba cada recepción y abajo los libros de la elegida. No guarda nada: si se
    /// pide anular una, devuelve cuál y por qué en <see cref="Anulacion"/>, y la anula <c>OrdenReposicionService</c>;
    /// si se pide devolver libros, deja la entrega en <see cref="Devolver"/>; si se pide revisar los precios, en <see cref="Revisar"/>.
    /// </summary>
    public sealed class FrmRecepcionesOrden : Form
    {
        private readonly DataGridView dgvEntregas = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvLineas = new() { Dock = DockStyle.Fill };
        private readonly Label lblAnulacion = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Tag = "BLANCO" };
        private readonly Button btnAnular = new() { Text = "Anular entrega", Size = new Size(150, 38) };
        private readonly Button btnDevolver = new() { Text = "Devolver al proveedor", Size = new Size(210, 38) };
        private readonly Button btnRevisar = new() { Text = "Revisar precios", Size = new Size(160, 38) };
        private readonly string numero;
        private readonly bool cerradaConFaltante;

        public (int RecepcionId, string Motivo)? Anulacion { get; private set; }
        public int? Devolver { get; private set; }
        public int? Revisar { get; private set; }

        /// <param name="puedeAnular">false si falta el permiso o si se está cargando otra entrega.</param>
        /// <param name="cerradaConFaltante">true para avisar que anular deja sin efecto ese cierre.</param>
        /// <param name="puedeDevolver">false si falta el permiso o si se está cargando otra entrega.</param>
        /// <param name="puedeRevisar">false si falta el permiso para modificar libros o si se está cargando otra entrega.</param>
        public FrmRecepcionesOrden(string numero, IReadOnlyList<RecepcionDTO> recepciones, bool puedeAnular, bool cerradaConFaltante, bool puedeDevolver,
            bool puedeRevisar)
        {
            this.numero = numero;
            this.cerradaConFaltante = cerradaConFaltante;
            Text = $"Recepciones de {numero}";
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(820, 520);
            MinimumSize = new Size(740, 420);

            GrillaHelper.ConfigurarListado(dgvEntregas);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Fecha), "Fecha", peso: 145, formato: "dd/MM/yyyy HH:mm");
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Remito), "Remito", peso: 100);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Usuario), "Recibió", peso: 105);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Unidades), "Unidades", peso: 88, derecha: true);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Monto), "Monto", peso: 90, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Situacion), "Estado", peso: 75);

            GrillaHelper.ConfigurarListado(dgvLineas);
            GrillaHelper.Columna(dgvLineas, nameof(LineaRecepcionDTO.Titulo), "Libro", peso: 260);
            GrillaHelper.Columna(dgvLineas, nameof(LineaRecepcionDTO.Cantidad), "Cantidad", peso: 70, derecha: true);
            GrillaHelper.Columna(dgvLineas, nameof(LineaRecepcionDTO.Costo), "Costo unit.", peso: 90, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvLineas, nameof(LineaRecepcionDTO.Subtotal), "Subtotal", peso: 90, formato: "N2", derecha: true);

            var filas = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
            filas.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            filas.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            filas.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            filas.Controls.Add(dgvEntregas, 0, 0);
            filas.Controls.Add(dgvLineas, 0, 1);
            filas.Controls.Add(lblAnulacion, 0, 2);

            var btnCerrar = new Button { Text = "Cerrar", Size = new Size(110, 38), DialogResult = DialogResult.Cancel };
            var pie = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            btnAnular.Visible = puedeAnular;
            btnDevolver.Visible = puedeDevolver;
            btnRevisar.Visible = puedeRevisar;
            pie.Controls.AddRange([btnCerrar, btnAnular, btnDevolver, btnRevisar]);
            Controls.Add(filas);
            Controls.Add(pie);
            CancelButton = btnCerrar;

            btnAnular.Click += (_, _) => PedirAnulacion();
            btnDevolver.Click += (_, _) =>
            {
                Devolver = Elegida?.RecepcionId;
                DialogResult = DialogResult.OK;
            };
            btnRevisar.Click += (_, _) =>
            {
                Revisar = Elegida?.RecepcionId;
                DialogResult = DialogResult.OK;
            };
            dgvEntregas.SelectionChanged += (_, _) => MostrarElegida();
            dgvEntregas.CellFormatting += (_, e) =>
            {
                if (e.CellStyle != null && e.RowIndex >= 0 && dgvEntregas.Rows[e.RowIndex].DataBoundItem is RecepcionDTO { Anulada: true })
                    e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = ScriptumTheme.TextoSuave;
            };
            dgvEntregas.DataSource = recepciones.ToList();
            MostrarElegida();
        }

        // La fila seleccionada, no CurrentRow: al moverse con el teclado, SelectionChanged llega antes de que cambie CurrentRow.
        private RecepcionDTO? Elegida => dgvEntregas.SelectedRows.Count == 1 ? dgvEntregas.SelectedRows[0].DataBoundItem as RecepcionDTO : null;

        private void MostrarElegida()
        {
            dgvLineas.DataSource = Elegida?.Lineas;
            btnAnular.Enabled = btnDevolver.Enabled = Elegida is { Anulada: false };
            btnRevisar.Enabled = Elegida is { Anulada: false, CambioCostos: true };
            lblAnulacion.Text = Elegida is { Anulada: true } r
                ? $"Anulada el {r.FechaAnulacion:dd/MM/yyyy HH:mm} por {r.UsuarioAnulacion}: {r.MotivoAnulacion}"
                : string.Empty;
        }

        /// <summary>Muestra qué va a pasar, pide el motivo y cierra la ventana con lo que hay que anular.</summary>
        private void PedirAnulacion()
        {
            if (Elegida is not { Anulada: false } entrega) return;

            const int maximo = 10;
            var libros = entrega.Lineas.Take(maximo).Select(l => $"• {l.Titulo}: {l.StockActual} → {l.StockActual - l.Cantidad}" +
                (l.Cantidad > l.StockActual ? "  (no alcanza)" : "")).ToList();
            if (entrega.Lineas.Count > maximo) libros.Add($"• y {entrega.Lineas.Count - maximo} libro(s) más");
            string consulta =
                $"Se va a anular la entrega del {entrega.Fecha:dd/MM/yyyy HH:mm}" + (entrega.Remito == null ? "" : $" (remito {entrega.Remito})") +
                $". Salen {entrega.Unidades} unidad(es) del stock:\n\n{string.Join("\n", libros)}\n\n" +
                (cerradaConFaltante ? "La orden se había cerrado con faltante: ese cierre queda sin efecto.\n" : "") +
                "Los costos del libro y del proveedor no se revierten: si se cargaron mal, corríjalos aparte.\n\n¿Anular la entrega?";
            if (MessageBox.Show(this, consulta, "Anular entrega", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            if (DlgTexto.Pedir(this, $"Anular entrega de {numero}", "Motivo de la anulación (obligatorio):") is not string motivo) return;
            Anulacion = (entrega.RecepcionId, motivo);
            DialogResult = DialogResult.OK;
        }
    }
}
