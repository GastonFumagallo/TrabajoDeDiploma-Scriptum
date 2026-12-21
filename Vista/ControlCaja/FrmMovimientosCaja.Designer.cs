namespace Vista.ControlCaja
{
    partial class FrmMovimientosCaja
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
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
            components = new System.ComponentModel.Container();
            lblEfectivoTitulo = new Label();
            lblEfectivo = new Label();
            dgvMovimientos = new DataGridView();
            lblResumen = new Label();
            panelAcciones = new Panel();
            btnIngreso = new Button();
            btnEgreso = new Button();
            btnAnular = new Button();
            btnCerrar = new Button();
            ((System.ComponentModel.ISupportInitialize)dgvMovimientos).BeginInit();
            panelAcciones.SuspendLayout();
            SuspendLayout();
            //
            // lblEfectivoTitulo
            //
            lblEfectivoTitulo.Location = new Point(16, 18);
            lblEfectivoTitulo.Name = "lblEfectivoTitulo";
            lblEfectivoTitulo.Size = new Size(240, 20);
            lblEfectivoTitulo.TabIndex = 0;
            lblEfectivoTitulo.AutoSize = true;
            lblEfectivoTitulo.Text = "Efectivo en caja ahora";
            //
            // lblEfectivo
            //
            lblEfectivo.Location = new Point(504, 10);
            lblEfectivo.Name = "lblEfectivo";
            lblEfectivo.Size = new Size(300, 34);
            lblEfectivo.TabIndex = 1;
            lblEfectivo.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            lblEfectivo.TextAlign = ContentAlignment.MiddleRight;
            //
            // dgvMovimientos
            //
            dgvMovimientos.Location = new Point(16, 52);
            dgvMovimientos.Name = "dgvMovimientos";
            dgvMovimientos.Size = new Size(788, 340);
            dgvMovimientos.TabIndex = 2;
            dgvMovimientos.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvMovimientos.RowHeadersWidth = 51;
            //
            // lblResumen
            //
            lblResumen.Location = new Point(16, 400);
            lblResumen.Name = "lblResumen";
            lblResumen.Size = new Size(788, 24);
            lblResumen.TabIndex = 3;
            //
            // panelAcciones
            //
            panelAcciones.Location = new Point(0, 430);
            panelAcciones.Name = "panelAcciones";
            panelAcciones.Size = new Size(820, 70);
            panelAcciones.TabIndex = 4;
            //
            // btnIngreso
            //
            btnIngreso.Location = new Point(16, 12);
            btnIngreso.Name = "btnIngreso";
            btnIngreso.Size = new Size(140, 44);
            btnIngreso.TabIndex = 5;
            btnIngreso.Text = "Nuevo ingreso";
            btnIngreso.UseVisualStyleBackColor = true;
            //
            // btnEgreso
            //
            btnEgreso.Location = new Point(166, 12);
            btnEgreso.Name = "btnEgreso";
            btnEgreso.Size = new Size(140, 44);
            btnEgreso.TabIndex = 6;
            btnEgreso.Text = "Nuevo egreso";
            btnEgreso.UseVisualStyleBackColor = true;
            //
            // btnAnular
            //
            btnAnular.Location = new Point(316, 12);
            btnAnular.Name = "btnAnular";
            btnAnular.Size = new Size(140, 44);
            btnAnular.TabIndex = 7;
            btnAnular.Enabled = false;
            btnAnular.Text = "Anular";
            btnAnular.UseVisualStyleBackColor = true;
            //
            // btnCerrar
            //
            btnCerrar.Location = new Point(664, 12);
            btnCerrar.Name = "btnCerrar";
            btnCerrar.Size = new Size(140, 44);
            btnCerrar.TabIndex = 8;
            btnCerrar.DialogResult = DialogResult.Cancel;
            btnCerrar.Text = "Cerrar";
            btnCerrar.UseVisualStyleBackColor = true;
            panelAcciones.Controls.Add(btnIngreso);
            panelAcciones.Controls.Add(btnEgreso);
            panelAcciones.Controls.Add(btnAnular);
            panelAcciones.Controls.Add(btnCerrar);
            //
            // FrmMovimientosCaja
            //
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = btnCerrar;
            ClientSize = new Size(820, 500);
            Controls.Add(lblEfectivoTitulo);
            Controls.Add(lblEfectivo);
            Controls.Add(dgvMovimientos);
            Controls.Add(lblResumen);
            Controls.Add(panelAcciones);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmMovimientosCaja";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Movimientos de caja";
            ((System.ComponentModel.ISupportInitialize)dgvMovimientos).EndInit();
            panelAcciones.ResumeLayout(false);
            panelAcciones.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblEfectivoTitulo;
        private Label lblEfectivo;
        private DataGridView dgvMovimientos;
        private Label lblResumen;
        private Panel panelAcciones;
        private Button btnIngreso;
        private Button btnEgreso;
        private Button btnAnular;
        private Button btnCerrar;
    }
}
