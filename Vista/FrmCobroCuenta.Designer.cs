namespace Vista
{
    partial class FrmCobroCuenta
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
            panelDatos = new Panel();
            lblInfo = new Label();
            lblImporte = new Label();
            numImporte = new NumericUpDown();
            lblMedio = new Label();
            cbMedio = new ComboBox();
            lblRecibido = new Label();
            numRecibido = new NumericUpDown();
            lblVuelto = new Label();
            lblObservacion = new Label();
            txtObservacion = new TextBox();
            lblAyuda = new Label();
            btnGuardar = new Button();
            btnCancelar = new Button();
            errorProvider = new ErrorProvider(components);
            ((System.ComponentModel.ISupportInitialize)numImporte).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numRecibido).BeginInit();
            ((System.ComponentModel.ISupportInitialize)errorProvider).BeginInit();
            panelDatos.SuspendLayout();
            SuspendLayout();
            //
            // panelDatos
            //
            panelDatos.Location = new Point(0, 0);
            panelDatos.Name = "panelDatos";
            panelDatos.Size = new Size(460, 340);
            panelDatos.TabIndex = 0;
            //
            // lblInfo
            //
            lblInfo.Location = new Point(16, 12);
            lblInfo.Name = "lblInfo";
            lblInfo.Size = new Size(428, 40);
            lblInfo.TabIndex = 1;
            //
            // lblImporte
            //
            lblImporte.Location = new Point(16, 58);
            lblImporte.Name = "lblImporte";
            lblImporte.Size = new Size(120, 20);
            lblImporte.TabIndex = 2;
            lblImporte.AutoSize = true;
            lblImporte.Text = "Importe que paga *";
            //
            // numImporte
            //
            numImporte.Location = new Point(16, 82);
            numImporte.Name = "numImporte";
            numImporte.Size = new Size(186, 27);
            numImporte.TabIndex = 3;
            numImporte.DecimalPlaces = 2;
            numImporte.Maximum = new decimal(new int[] { 99999999, 0, 0, 0 });
            numImporte.TextAlign = HorizontalAlignment.Right;
            numImporte.ThousandsSeparator = true;
            //
            // lblMedio
            //
            lblMedio.Location = new Point(228, 58);
            lblMedio.Name = "lblMedio";
            lblMedio.Size = new Size(120, 20);
            lblMedio.TabIndex = 4;
            lblMedio.AutoSize = true;
            lblMedio.Text = "Medio de pago *";
            //
            // cbMedio
            //
            cbMedio.Location = new Point(228, 82);
            cbMedio.Name = "cbMedio";
            cbMedio.Size = new Size(196, 28);
            cbMedio.TabIndex = 5;
            cbMedio.DropDownStyle = ComboBoxStyle.DropDownList;
            //
            // lblRecibido
            //
            lblRecibido.Location = new Point(16, 122);
            lblRecibido.Name = "lblRecibido";
            lblRecibido.Size = new Size(120, 20);
            lblRecibido.TabIndex = 6;
            lblRecibido.AutoSize = true;
            lblRecibido.Text = "Recibido";
            //
            // numRecibido
            //
            numRecibido.Location = new Point(16, 146);
            numRecibido.Name = "numRecibido";
            numRecibido.Size = new Size(186, 27);
            numRecibido.TabIndex = 7;
            numRecibido.DecimalPlaces = 2;
            numRecibido.Maximum = new decimal(new int[] { 99999999, 0, 0, 0 });
            numRecibido.TextAlign = HorizontalAlignment.Right;
            numRecibido.ThousandsSeparator = true;
            //
            // lblVuelto
            //
            lblVuelto.Location = new Point(228, 144);
            lblVuelto.Name = "lblVuelto";
            lblVuelto.Size = new Size(216, 30);
            lblVuelto.TabIndex = 8;
            lblVuelto.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            lblVuelto.TextAlign = ContentAlignment.MiddleLeft;
            //
            // lblObservacion
            //
            lblObservacion.Location = new Point(16, 186);
            lblObservacion.Name = "lblObservacion";
            lblObservacion.Size = new Size(160, 20);
            lblObservacion.TabIndex = 9;
            lblObservacion.AutoSize = true;
            lblObservacion.Text = "Observación (opcional)";
            //
            // txtObservacion
            //
            txtObservacion.Location = new Point(16, 210);
            txtObservacion.Name = "txtObservacion";
            txtObservacion.Size = new Size(408, 27);
            txtObservacion.TabIndex = 10;
            //
            // lblAyuda
            //
            lblAyuda.Location = new Point(16, 244);
            lblAyuda.Name = "lblAyuda";
            lblAyuda.Size = new Size(428, 24);
            lblAyuda.TabIndex = 11;
            lblAyuda.Text = "Sin recargo ni descuento: baja la deuda por lo que paga.";
            //
            // btnGuardar
            //
            btnGuardar.Location = new Point(164, 282);
            btnGuardar.Name = "btnGuardar";
            btnGuardar.Size = new Size(150, 44);
            btnGuardar.TabIndex = 12;
            btnGuardar.Text = "Registrar cobro";
            btnGuardar.UseVisualStyleBackColor = true;
            //
            // btnCancelar
            //
            btnCancelar.Location = new Point(324, 282);
            btnCancelar.Name = "btnCancelar";
            btnCancelar.Size = new Size(120, 44);
            btnCancelar.TabIndex = 13;
            btnCancelar.DialogResult = DialogResult.Cancel;
            btnCancelar.Text = "Cancelar";
            btnCancelar.UseVisualStyleBackColor = true;
            panelDatos.Controls.Add(lblInfo);
            panelDatos.Controls.Add(lblImporte);
            panelDatos.Controls.Add(numImporte);
            panelDatos.Controls.Add(lblMedio);
            panelDatos.Controls.Add(cbMedio);
            panelDatos.Controls.Add(lblRecibido);
            panelDatos.Controls.Add(numRecibido);
            panelDatos.Controls.Add(lblVuelto);
            panelDatos.Controls.Add(lblObservacion);
            panelDatos.Controls.Add(txtObservacion);
            panelDatos.Controls.Add(lblAyuda);
            panelDatos.Controls.Add(btnGuardar);
            panelDatos.Controls.Add(btnCancelar);
            //
            // errorProvider
            //
            errorProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;
            errorProvider.ContainerControl = this;
            //
            // FrmCobroCuenta
            //
            AcceptButton = btnGuardar;
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = btnCancelar;
            ClientSize = new Size(460, 340);
            Controls.Add(panelDatos);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmCobroCuenta";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Registrar cobro";
            ((System.ComponentModel.ISupportInitialize)numImporte).EndInit();
            ((System.ComponentModel.ISupportInitialize)numRecibido).EndInit();
            ((System.ComponentModel.ISupportInitialize)errorProvider).EndInit();
            panelDatos.ResumeLayout(false);
            panelDatos.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Panel panelDatos;
        private Label lblInfo;
        private Label lblImporte;
        private NumericUpDown numImporte;
        private Label lblMedio;
        private ComboBox cbMedio;
        private Label lblRecibido;
        private NumericUpDown numRecibido;
        private Label lblVuelto;
        private Label lblObservacion;
        private TextBox txtObservacion;
        private Label lblAyuda;
        private Button btnGuardar;
        private Button btnCancelar;
        private ErrorProvider errorProvider;
    }
}
