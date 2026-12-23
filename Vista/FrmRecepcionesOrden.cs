using Modelo;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Vista.Comun;

namespace Vista
{
    /// <summary>Entregas de una orden de reposición: arriba cada recepción y abajo los libros de la elegida.</summary>
    public sealed class FrmRecepcionesOrden : Form
    {
        private readonly DataGridView dgvEntregas = new() { Dock = DockStyle.Fill };
        private readonly DataGridView dgvLineas = new() { Dock = DockStyle.Fill };

        public FrmRecepcionesOrden(string numero, IReadOnlyList<RecepcionDTO> recepciones)
        {
            Text = $"Recepciones de {numero}";
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(820, 520);
            MinimumSize = new Size(640, 420);

            GrillaHelper.ConfigurarListado(dgvEntregas);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Fecha), "Fecha", peso: 110, formato: "dd/MM/yyyy HH:mm");
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Remito), "Remito", peso: 120);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Usuario), "Recibió", peso: 110);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Unidades), "Unidades", peso: 70, derecha: true);
            GrillaHelper.Columna(dgvEntregas, nameof(RecepcionDTO.Monto), "Monto", peso: 90, formato: "N2", derecha: true);

            GrillaHelper.ConfigurarListado(dgvLineas);
            GrillaHelper.Columna(dgvLineas, nameof(LineaRecepcionDTO.Titulo), "Libro", peso: 260);
            GrillaHelper.Columna(dgvLineas, nameof(LineaRecepcionDTO.Cantidad), "Cantidad", peso: 70, derecha: true);
            GrillaHelper.Columna(dgvLineas, nameof(LineaRecepcionDTO.Costo), "Costo unit.", peso: 90, formato: "N2", derecha: true);
            GrillaHelper.Columna(dgvLineas, nameof(LineaRecepcionDTO.Subtotal), "Subtotal", peso: 90, formato: "N2", derecha: true);

            var filas = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
            filas.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            filas.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            filas.Controls.Add(dgvEntregas, 0, 0);
            filas.Controls.Add(dgvLineas, 0, 1);

            var btnCerrar = new Button { Text = "Cerrar", Dock = DockStyle.Bottom, Height = 40, DialogResult = DialogResult.Cancel };
            Controls.Add(filas);
            Controls.Add(btnCerrar);
            CancelButton = btnCerrar;

            dgvEntregas.SelectionChanged += (_, _) =>
                dgvLineas.DataSource = (dgvEntregas.CurrentRow?.DataBoundItem as RecepcionDTO)?.Lineas;
            dgvEntregas.DataSource = recepciones.ToList();
        }
    }
}
