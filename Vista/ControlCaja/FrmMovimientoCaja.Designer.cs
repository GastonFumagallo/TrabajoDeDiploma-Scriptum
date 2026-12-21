namespace Vista.ControlCaja
{
    partial class FrmMovimientoCaja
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
            lblConcepto = new Label();
            cbConcepto = new ComboBox();
            lblImporte = new Label();
            numImporte = new NumericUpDown();
            lblDetalle = new Label();
            txtDetalle = new TextBox();
            lblAyuda = new Label();
            btnGuardar = new Button();
            btnCancelar = new Button();
            errorProvider = new ErrorProvider(components);
            ((System.ComponentModel.ISupportInitialize)numImporte).BeginInit();
            ((System.ComponentModel.ISupportInitialize)errorProvider).BeginInit();
            panelDatos.SuspendLayout();
            SuspendLayout();
            //
            // panelDatos
            //
            panelDatos.Location = new Point(0, 0);
            panelDatos.Name = "panelDatos";
            panelDatos.Size = new Size(460, 290);
            panelDatos.TabIndex = 0;
            //
            // lblInfo
            //
            lblInfo.Location = new Point(16, 14);
            lblInfo.Name = "lblInfo";
            lblInfo.Size = new Size(428, 24);
            lblInfo.TabIndex = 1;
            //
            // lblConcepto
            //
            lblConcepto.Location = new Point(16, 50);
            lblConcepto.Name = "lblConcepto";
            lblConcepto.Size = new Size(90, 20);
            lblConcepto.TabIndex = 2;
            lblConcepto.AutoSize = true;
            lblConcepto.Text = "Concepto *";
            //
            // cbConcepto
            //
            cbConcepto.Location = new Point(16, 74);
            cbConcepto.Name = "cbConcepto";
            cbConcepto.Size = new Size(200, 28);
            cbConcepto.TabIndex = 3;
            cbConcepto.DropDownStyle = ComboBoxStyle.DropDownList;
            //
            // lblImporte
            //
            lblImporte.Location = new Point(238, 50);
            lblImporte.Name = "lblImporte";
            lblImporte.Size = new Size(80, 20);
            lblImporte.TabIndex = 4;
            lblImporte.AutoSize = true;
            lblImporte.Text = "Importe *";
            //
            // numImporte
            //
            numImporte.Location = new Point(238, 74);
            numImporte.Name = "numImporte";
            numImporte.Size = new Size(186, 27);
            numImporte.TabIndex = 5;
            numImporte.DecimalPlaces = 2;
            numImporte.Maximum = new decimal(new int[] { 99999999, 0, 0, 0 });
            numImporte.TextAlign = HorizontalAlignment.Right;
            numImporte.ThousandsSeparator = true;
            //
            // lblDetalle
            //
            lblDetalle.Location = new Point(16, 116);
            lblDetalle.Name = "lblDetalle";
            lblDetalle.Size = new Size(140, 20);
            lblDetalle.TabIndex = 6;
            lblDetalle.AutoSize = true;
            lblDetalle.Text = "Detalle *";
            //
            // txtDetalle
            //
            txtDetalle.Location = new Point(16, 140);
            txtDetalle.Name = "txtDetalle";
            txtDetalle.Size = new Size(408, 27);
            txtDetalle.TabIndex = 7;
            //
            // lblAyuda
            //
            lblAyuda.Location = new Point(16, 178);
            lblAyuda.Name = "lblAyuda";
            lblAyuda.Size = new Size(428, 44);
            lblAyuda.TabIndex = 8;
            lblAyuda.Text = "Sólo efectivo. Se suma o se resta del arqueo de la caja y queda registrado a tu nombre.";
            //
            // btnGuardar
            //
            btnGuardar.Location = new Point(194, 232);
            btnGuardar.Name = "btnGuardar";
            btnGuardar.Size = new Size(120, 44);
            btnGuardar.TabIndex = 9;
            btnGuardar.Text = "Registrar";
            btnGuardar.UseVisualStyleBackColor = true;
            //
            // btnCancelar
            //
            btnCancelar.Location = new Point(324, 232);
            btnCancelar.Name = "btnCancelar";
            btnCancelar.Size = new Size(120, 44);
            btnCancelar.TabIndex = 10;
            btnCancelar.DialogResult = DialogResult.Cancel;
            btnCancelar.Text = "Cancelar";
            btnCancelar.UseVisualStyleBackColor = true;
            panelDatos.Controls.Add(lblInfo);
            panelDatos.Controls.Add(lblConcepto);
            panelDatos.Controls.Add(cbConcepto);
            panelDatos.Controls.Add(lblImporte);
            panelDatos.Controls.Add(numImporte);
            panelDatos.Controls.Add(lblDetalle);
            panelDatos.Controls.Add(txtDetalle);
            panelDatos.Controls.Add(lblAyuda);
            panelDatos.Controls.Add(btnGuardar);
            panelDatos.Controls.Add(btnCancelar);
            //
            // errorProvider
            //
            errorProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;
            errorProvider.ContainerControl = this;
            //
            // FrmMovimientoCaja
            //
            AcceptButton = btnGuardar;
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = btnCancelar;
            ClientSize = new Size(460, 290);
            Controls.Add(panelDatos);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmMovimientoCaja";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Movimiento de caja";
            ((System.ComponentModel.ISupportInitialize)numImporte).EndInit();
            ((System.ComponentModel.ISupportInitialize)errorProvider).EndInit();
            panelDatos.ResumeLayout(false);
            panelDatos.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Panel panelDatos;
        private Label lblInfo;
        private Label lblConcepto;
        private ComboBox cbConcepto;
        private Label lblImporte;
        private NumericUpDown numImporte;
        private Label lblDetalle;
        private TextBox txtDetalle;
        private Label lblAyuda;
        private Button btnGuardar;
        private Button btnCancelar;
        private ErrorProvider errorProvider;
    }
}
