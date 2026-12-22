namespace Vista
{
    partial class FrmCuentaCorriente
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
            lblLimiteTitulo = new Label();
            lblLimite = new Label();
            lblSaldoTitulo = new Label();
            lblSaldo = new Label();
            lblDisponibleTitulo = new Label();
            lblDisponible = new Label();
            dgvRenglones = new DataGridView();
            lblAviso = new Label();
            panelAcciones = new Panel();
            btnCobrar = new Button();
            btnComprobante = new Button();
            btnAnular = new Button();
            btnCerrar = new Button();
            ((System.ComponentModel.ISupportInitialize)dgvRenglones).BeginInit();
            panelAcciones.SuspendLayout();
            SuspendLayout();
            //
            // lblLimiteTitulo
            //
            lblLimiteTitulo.Location = new Point(16, 10);
            lblLimiteTitulo.Name = "lblLimiteTitulo";
            lblLimiteTitulo.Size = new Size(200, 20);
            lblLimiteTitulo.TabIndex = 0;
            lblLimiteTitulo.Text = "Límite";
            //
            // lblLimite
            //
            lblLimite.Location = new Point(14, 32);
            lblLimite.Name = "lblLimite";
            lblLimite.Size = new Size(280, 34);
            lblLimite.TabIndex = 1;
            lblLimite.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            //
            // lblSaldoTitulo
            //
            lblSaldoTitulo.Location = new Point(316, 10);
            lblSaldoTitulo.Name = "lblSaldoTitulo";
            lblSaldoTitulo.Size = new Size(200, 20);
            lblSaldoTitulo.TabIndex = 2;
            lblSaldoTitulo.Text = "Debe";
            //
            // lblSaldo
            //
            lblSaldo.Location = new Point(314, 32);
            lblSaldo.Name = "lblSaldo";
            lblSaldo.Size = new Size(280, 34);
            lblSaldo.TabIndex = 3;
            lblSaldo.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            //
            // lblDisponibleTitulo
            //
            lblDisponibleTitulo.Location = new Point(616, 10);
            lblDisponibleTitulo.Name = "lblDisponibleTitulo";
            lblDisponibleTitulo.Size = new Size(200, 20);
            lblDisponibleTitulo.TabIndex = 4;
            lblDisponibleTitulo.Text = "Disponible";
            //
            // lblDisponible
            //
            lblDisponible.Location = new Point(614, 32);
            lblDisponible.Name = "lblDisponible";
            lblDisponible.Size = new Size(270, 34);
            lblDisponible.TabIndex = 5;
            lblDisponible.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            //
            // dgvRenglones
            //
            dgvRenglones.Location = new Point(16, 76);
            dgvRenglones.Name = "dgvRenglones";
            dgvRenglones.Size = new Size(868, 356);
            dgvRenglones.TabIndex = 6;
            dgvRenglones.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvRenglones.RowHeadersWidth = 51;
            //
            // lblAviso
            //
            lblAviso.Location = new Point(16, 440);
            lblAviso.Name = "lblAviso";
            lblAviso.Size = new Size(868, 24);
            lblAviso.TabIndex = 7;
            //
            // panelAcciones
            //
            panelAcciones.Location = new Point(0, 470);
            panelAcciones.Name = "panelAcciones";
            panelAcciones.Size = new Size(900, 70);
            panelAcciones.TabIndex = 8;
            //
            // btnCobrar
            //
            btnCobrar.Location = new Point(16, 12);
            btnCobrar.Name = "btnCobrar";
            btnCobrar.Size = new Size(160, 44);
            btnCobrar.TabIndex = 9;
            btnCobrar.Enabled = false;
            btnCobrar.Text = "Registrar cobro";
            btnCobrar.UseVisualStyleBackColor = true;
            //
            // btnComprobante
            //
            btnComprobante.Location = new Point(186, 12);
            btnComprobante.Name = "btnComprobante";
            btnComprobante.Size = new Size(160, 44);
            btnComprobante.TabIndex = 10;
            btnComprobante.Enabled = false;
            btnComprobante.Text = "Ver comprobante";
            btnComprobante.UseVisualStyleBackColor = true;
            //
            // btnAnular
            //
            btnAnular.Location = new Point(356, 12);
            btnAnular.Name = "btnAnular";
            btnAnular.Size = new Size(160, 44);
            btnAnular.TabIndex = 11;
            btnAnular.Enabled = false;
            btnAnular.Text = "Anular cobro";
            btnAnular.UseVisualStyleBackColor = true;
            //
            // btnCerrar
            //
            btnCerrar.Location = new Point(744, 12);
            btnCerrar.Name = "btnCerrar";
            btnCerrar.Size = new Size(140, 44);
            btnCerrar.TabIndex = 12;
            btnCerrar.DialogResult = DialogResult.Cancel;
            btnCerrar.Text = "Cerrar";
            btnCerrar.UseVisualStyleBackColor = true;
            panelAcciones.Controls.Add(btnCobrar);
            panelAcciones.Controls.Add(btnComprobante);
            panelAcciones.Controls.Add(btnAnular);
            panelAcciones.Controls.Add(btnCerrar);
            //
            // FrmCuentaCorriente
            //
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = btnCerrar;
            ClientSize = new Size(900, 540);
            Controls.Add(lblLimiteTitulo);
            Controls.Add(lblLimite);
            Controls.Add(lblSaldoTitulo);
            Controls.Add(lblSaldo);
            Controls.Add(lblDisponibleTitulo);
            Controls.Add(lblDisponible);
            Controls.Add(dgvRenglones);
            Controls.Add(lblAviso);
            Controls.Add(panelAcciones);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmCuentaCorriente";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Cuenta corriente";
            ((System.ComponentModel.ISupportInitialize)dgvRenglones).EndInit();
            panelAcciones.ResumeLayout(false);
            panelAcciones.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblLimiteTitulo;
        private Label lblLimite;
        private Label lblSaldoTitulo;
        private Label lblSaldo;
        private Label lblDisponibleTitulo;
        private Label lblDisponible;
        private DataGridView dgvRenglones;
        private Label lblAviso;
        private Panel panelAcciones;
        private Button btnCobrar;
        private Button btnComprobante;
        private Button btnAnular;
        private Button btnCerrar;
    }
}
