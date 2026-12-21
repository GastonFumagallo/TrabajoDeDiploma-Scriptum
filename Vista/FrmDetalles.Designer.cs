namespace Vista
{
    partial class FrmDetalles
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            lblLibros = new Label();
            dgvDetalles = new DataGridView();
            lblDevoluciones = new Label();
            dgvDevoluciones = new DataGridView();
            btnVerComprobante = new Button();
            btnAnularDevolucion = new Button();
            btnCerrar = new Button();
            ((System.ComponentModel.ISupportInitialize)dgvDetalles).BeginInit();
            ((System.ComponentModel.ISupportInitialize)dgvDevoluciones).BeginInit();
            SuspendLayout();
            //
            // lblLibros
            //
            lblLibros.Name = "lblLibros";
            lblLibros.TabIndex = 0;
            lblLibros.AutoSize = true;
            lblLibros.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            lblLibros.Location = new Point(16, 12);
            lblLibros.Text = "Libros";
            //
            // dgvDetalles
            //
            dgvDetalles.Name = "dgvDetalles";
            dgvDetalles.TabIndex = 1;
            dgvDetalles.Location = new Point(16, 44);
            dgvDetalles.Size = new Size(928, 210);
            dgvDetalles.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvDetalles.RowHeadersWidth = 51;
            //
            // lblDevoluciones
            //
            lblDevoluciones.Name = "lblDevoluciones";
            lblDevoluciones.TabIndex = 2;
            lblDevoluciones.AutoSize = true;
            lblDevoluciones.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            lblDevoluciones.Location = new Point(16, 268);
            lblDevoluciones.Text = "Devoluciones";
            //
            // dgvDevoluciones
            //
            dgvDevoluciones.Name = "dgvDevoluciones";
            dgvDevoluciones.TabIndex = 3;
            dgvDevoluciones.Location = new Point(16, 300);
            dgvDevoluciones.Size = new Size(928, 184);
            dgvDevoluciones.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvDevoluciones.RowHeadersWidth = 51;
            //
            // btnVerComprobante
            //
            btnVerComprobante.Name = "btnVerComprobante";
            btnVerComprobante.TabIndex = 4;
            btnVerComprobante.Location = new Point(16, 500);
            btnVerComprobante.Size = new Size(180, 44);
            btnVerComprobante.Enabled = false;
            btnVerComprobante.Text = "Ver comprobante";
            btnVerComprobante.UseVisualStyleBackColor = true;
            //
            // btnAnularDevolucion
            //
            btnAnularDevolucion.Name = "btnAnularDevolucion";
            btnAnularDevolucion.TabIndex = 5;
            btnAnularDevolucion.Location = new Point(206, 500);
            btnAnularDevolucion.Size = new Size(180, 44);
            btnAnularDevolucion.Enabled = false;
            btnAnularDevolucion.Text = "Anular devolución";
            btnAnularDevolucion.UseVisualStyleBackColor = true;
            //
            // btnCerrar
            //
            btnCerrar.Name = "btnCerrar";
            btnCerrar.TabIndex = 6;
            btnCerrar.DialogResult = DialogResult.Cancel;
            btnCerrar.Location = new Point(824, 500);
            btnCerrar.Size = new Size(120, 44);
            btnCerrar.Text = "Cerrar";
            btnCerrar.UseVisualStyleBackColor = true;
            //
            // FrmDetalles
            //
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = btnCerrar;
            ClientSize = new Size(960, 560);
            Controls.Add(lblLibros);
            Controls.Add(dgvDetalles);
            Controls.Add(lblDevoluciones);
            Controls.Add(dgvDevoluciones);
            Controls.Add(btnVerComprobante);
            Controls.Add(btnAnularDevolucion);
            Controls.Add(btnCerrar);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmDetalles";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Detalle de la venta";
            ((System.ComponentModel.ISupportInitialize)dgvDetalles).EndInit();
            ((System.ComponentModel.ISupportInitialize)dgvDevoluciones).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblLibros;
        private DataGridView dgvDetalles;
        private Label lblDevoluciones;
        private DataGridView dgvDevoluciones;
        private Button btnVerComprobante;
        private Button btnAnularDevolucion;
        private Button btnCerrar;
    }
}
