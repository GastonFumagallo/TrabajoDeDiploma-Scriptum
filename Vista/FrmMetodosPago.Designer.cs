namespace Vista
{
    partial class FrmMetodosPago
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
            dgvMedios = new DataGridView();
            panelEdicion = new Panel();
            lblTitulo = new Label();
            lblNombre = new Label();
            txtNombre = new TextBox();
            lblTipo = new Label();
            cbTipo = new ComboBox();
            lblAjuste = new Label();
            numAjuste = new NumericUpDown();
            lblEjemplo = new Label();
            lblAyuda = new Label();
            btnNuevo = new Button();
            btnGuardar = new Button();
            btnEstado = new Button();
            btnCerrar = new Button();
            errorProvider = new ErrorProvider(components);
            ((System.ComponentModel.ISupportInitialize)dgvMedios).BeginInit();
            panelEdicion.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numAjuste).BeginInit();
            ((System.ComponentModel.ISupportInitialize)errorProvider).BeginInit();
            SuspendLayout();
            //
            // dgvMedios
            //
            dgvMedios.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvMedios.Location = new Point(16, 16);
            dgvMedios.Name = "dgvMedios";
            dgvMedios.RowHeadersWidth = 51;
            dgvMedios.Size = new Size(688, 230);
            dgvMedios.TabIndex = 0;
            //
            // panelEdicion
            //
            panelEdicion.Controls.Add(lblTitulo);
            panelEdicion.Controls.Add(lblNombre);
            panelEdicion.Controls.Add(txtNombre);
            panelEdicion.Controls.Add(lblTipo);
            panelEdicion.Controls.Add(cbTipo);
            panelEdicion.Controls.Add(lblAjuste);
            panelEdicion.Controls.Add(numAjuste);
            panelEdicion.Controls.Add(lblEjemplo);
            panelEdicion.Controls.Add(lblAyuda);
            panelEdicion.Controls.Add(btnNuevo);
            panelEdicion.Controls.Add(btnGuardar);
            panelEdicion.Controls.Add(btnEstado);
            panelEdicion.Location = new Point(16, 256);
            panelEdicion.Name = "panelEdicion";
            panelEdicion.Size = new Size(688, 236);
            panelEdicion.TabIndex = 1;
            //
            // lblTitulo
            //
            lblTitulo.AutoEllipsis = true;
            lblTitulo.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            lblTitulo.Location = new Point(0, 4);
            lblTitulo.Name = "lblTitulo";
            lblTitulo.Size = new Size(688, 28);
            lblTitulo.TabIndex = 0;
            //
            // lblNombre
            //
            lblNombre.AutoSize = true;
            lblNombre.Location = new Point(0, 40);
            lblNombre.Name = "lblNombre";
            lblNombre.Size = new Size(74, 20);
            lblNombre.TabIndex = 1;
            lblNombre.Text = "Nombre *";
            //
            // txtNombre
            //
            txtNombre.Location = new Point(0, 64);
            txtNombre.Name = "txtNombre";
            txtNombre.Size = new Size(290, 27);
            txtNombre.TabIndex = 2;
            //
            // lblTipo
            //
            lblTipo.AutoSize = true;
            lblTipo.Location = new Point(320, 40);
            lblTipo.Name = "lblTipo";
            lblTipo.Size = new Size(49, 20);
            lblTipo.TabIndex = 3;
            lblTipo.Text = "Tipo *";
            //
            // cbTipo
            //
            cbTipo.DropDownStyle = ComboBoxStyle.DropDownList;
            cbTipo.Location = new Point(320, 64);
            cbTipo.Name = "cbTipo";
            cbTipo.Size = new Size(170, 28);
            cbTipo.TabIndex = 4;
            //
            // lblAjuste
            //
            lblAjuste.AutoSize = true;
            lblAjuste.Location = new Point(520, 40);
            lblAjuste.Name = "lblAjuste";
            lblAjuste.Size = new Size(80, 20);
            lblAjuste.TabIndex = 5;
            lblAjuste.Text = "Ajuste (%)";
            //
            // numAjuste
            //
            numAjuste.DecimalPlaces = 2;
            numAjuste.Location = new Point(520, 64);
            numAjuste.Name = "numAjuste";
            numAjuste.Size = new Size(120, 27);
            numAjuste.TabIndex = 6;
            numAjuste.TextAlign = HorizontalAlignment.Right;
            //
            // lblEjemplo
            //
            lblEjemplo.Location = new Point(0, 104);
            lblEjemplo.Name = "lblEjemplo";
            lblEjemplo.Size = new Size(688, 24);
            lblEjemplo.TabIndex = 7;
            //
            // lblAyuda
            //
            lblAyuda.Location = new Point(0, 130);
            lblAyuda.Name = "lblAyuda";
            lblAyuda.Size = new Size(688, 24);
            lblAyuda.TabIndex = 8;
            //
            // btnNuevo
            //
            btnNuevo.Location = new Point(0, 176);
            btnNuevo.Name = "btnNuevo";
            btnNuevo.Size = new Size(120, 44);
            btnNuevo.TabIndex = 9;
            btnNuevo.Text = "Nuevo";
            btnNuevo.UseVisualStyleBackColor = true;
            //
            // btnGuardar
            //
            btnGuardar.Location = new Point(130, 176);
            btnGuardar.Name = "btnGuardar";
            btnGuardar.Size = new Size(120, 44);
            btnGuardar.TabIndex = 10;
            btnGuardar.Text = "Guardar";
            btnGuardar.UseVisualStyleBackColor = true;
            //
            // btnEstado
            //
            btnEstado.Location = new Point(260, 176);
            btnEstado.Name = "btnEstado";
            btnEstado.Size = new Size(130, 44);
            btnEstado.TabIndex = 11;
            btnEstado.Text = "Desactivar";
            btnEstado.UseVisualStyleBackColor = true;
            //
            // btnCerrar
            //
            btnCerrar.DialogResult = DialogResult.Cancel;
            btnCerrar.Location = new Point(584, 498);
            btnCerrar.Name = "btnCerrar";
            btnCerrar.Size = new Size(120, 44);
            btnCerrar.TabIndex = 2;
            btnCerrar.Text = "Cerrar";
            btnCerrar.UseVisualStyleBackColor = true;
            //
            // errorProvider
            //
            errorProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;
            errorProvider.ContainerControl = this;
            //
            // FrmMetodosPago
            //
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = btnCerrar;
            ClientSize = new Size(720, 558);
            Controls.Add(btnCerrar);
            Controls.Add(panelEdicion);
            Controls.Add(dgvMedios);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmMetodosPago";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Medios de pago";
            ((System.ComponentModel.ISupportInitialize)dgvMedios).EndInit();
            panelEdicion.ResumeLayout(false);
            panelEdicion.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numAjuste).EndInit();
            ((System.ComponentModel.ISupportInitialize)errorProvider).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private DataGridView dgvMedios;
        private Panel panelEdicion;
        private Label lblTitulo;
        private Label lblNombre;
        private TextBox txtNombre;
        private Label lblTipo;
        private ComboBox cbTipo;
        private Label lblAjuste;
        private NumericUpDown numAjuste;
        private Label lblEjemplo;
        private Label lblAyuda;
        private Button btnNuevo;
        private Button btnGuardar;
        private Button btnEstado;
        private Button btnCerrar;
        private ErrorProvider errorProvider;
    }
}
