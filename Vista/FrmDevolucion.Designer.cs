namespace Vista
{
    partial class FrmDevolucion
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
            components = new System.ComponentModel.Container();
            lblVenta = new Label();
            dgvLibros = new DataGridView();
            btnDevolverTodo = new Button();
            lblMotivoTitulo = new Label();
            txtMotivo = new TextBox();
            lblListaTitulo = new Label();
            lblLista = new Label();
            lblAjusteTitulo = new Label();
            lblAjuste = new Label();
            lblTotalTitulo = new Label();
            lblTotal = new Label();
            lblMedio = new Label();
            btnRegistrar = new Button();
            btnCancelar = new Button();
            errorProvider = new ErrorProvider(components);
            ((System.ComponentModel.ISupportInitialize)dgvLibros).BeginInit();
            ((System.ComponentModel.ISupportInitialize)errorProvider).BeginInit();
            SuspendLayout();
            //
            // lblVenta
            //
            lblVenta.Name = "lblVenta";
            lblVenta.TabIndex = 0;
            lblVenta.Location = new Point(16, 14);
            lblVenta.Size = new Size(868, 24);
            //
            // dgvLibros
            //
            dgvLibros.Name = "dgvLibros";
            dgvLibros.TabIndex = 1;
            dgvLibros.Location = new Point(16, 46);
            dgvLibros.Size = new Size(868, 200);
            dgvLibros.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvLibros.RowHeadersWidth = 51;
            //
            // btnDevolverTodo
            //
            btnDevolverTodo.Name = "btnDevolverTodo";
            btnDevolverTodo.TabIndex = 2;
            btnDevolverTodo.Location = new Point(734, 254);
            btnDevolverTodo.Size = new Size(150, 38);
            btnDevolverTodo.Tag = "Neutro";
            btnDevolverTodo.Text = "Devolver todo";
            btnDevolverTodo.UseVisualStyleBackColor = true;
            //
            // lblMotivoTitulo
            //
            lblMotivoTitulo.Name = "lblMotivoTitulo";
            lblMotivoTitulo.TabIndex = 3;
            lblMotivoTitulo.AutoSize = true;
            lblMotivoTitulo.Location = new Point(16, 290);
            lblMotivoTitulo.Text = "Motivo *";
            //
            // txtMotivo
            //
            txtMotivo.Name = "txtMotivo";
            txtMotivo.TabIndex = 4;
            txtMotivo.Location = new Point(16, 314);
            txtMotivo.Size = new Size(840, 56);
            txtMotivo.Multiline = true;
            txtMotivo.ScrollBars = ScrollBars.Vertical;
            //
            // lblListaTitulo
            //
            lblListaTitulo.Name = "lblListaTitulo";
            lblListaTitulo.TabIndex = 5;
            lblListaTitulo.AutoSize = true;
            lblListaTitulo.Location = new Point(16, 384);
            lblListaTitulo.Text = "Precio de lista";
            //
            // lblLista
            //
            lblLista.Name = "lblLista";
            lblLista.TabIndex = 6;
            lblLista.Location = new Point(684, 384);
            lblLista.Size = new Size(200, 22);
            lblLista.TextAlign = ContentAlignment.MiddleRight;
            //
            // lblAjusteTitulo
            //
            lblAjusteTitulo.Name = "lblAjusteTitulo";
            lblAjusteTitulo.TabIndex = 7;
            lblAjusteTitulo.AutoSize = true;
            lblAjusteTitulo.Location = new Point(16, 410);
            lblAjusteTitulo.Text = "Descuentos y recargos de la venta";
            //
            // lblAjuste
            //
            lblAjuste.Name = "lblAjuste";
            lblAjuste.TabIndex = 8;
            lblAjuste.Location = new Point(684, 410);
            lblAjuste.Size = new Size(200, 22);
            lblAjuste.TextAlign = ContentAlignment.MiddleRight;
            //
            // lblTotalTitulo
            //
            lblTotalTitulo.Name = "lblTotalTitulo";
            lblTotalTitulo.TabIndex = 9;
            lblTotalTitulo.AutoSize = true;
            lblTotalTitulo.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            lblTotalTitulo.Location = new Point(16, 438);
            lblTotalTitulo.Text = "A DEVOLVER";
            //
            // lblTotal
            //
            lblTotal.Name = "lblTotal";
            lblTotal.TabIndex = 10;
            lblTotal.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            lblTotal.Location = new Point(584, 434);
            lblTotal.Size = new Size(300, 34);
            lblTotal.TextAlign = ContentAlignment.MiddleRight;
            //
            // lblMedio
            //
            lblMedio.Name = "lblMedio";
            lblMedio.TabIndex = 11;
            lblMedio.Location = new Point(16, 470);
            lblMedio.Size = new Size(868, 24);
            //
            // btnRegistrar
            //
            btnRegistrar.Name = "btnRegistrar";
            btnRegistrar.TabIndex = 12;
            btnRegistrar.Location = new Point(554, 504);
            btnRegistrar.Size = new Size(200, 44);
            btnRegistrar.Text = "Registrar devolución";
            btnRegistrar.UseVisualStyleBackColor = true;
            //
            // btnCancelar
            //
            btnCancelar.Name = "btnCancelar";
            btnCancelar.TabIndex = 13;
            btnCancelar.DialogResult = DialogResult.Cancel;
            btnCancelar.Location = new Point(764, 504);
            btnCancelar.Size = new Size(120, 44);
            btnCancelar.Text = "Cancelar";
            btnCancelar.UseVisualStyleBackColor = true;
            //
            // errorProvider
            //
            errorProvider.ContainerControl = this;
            //
            // FrmDevolucion
            //
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = btnCancelar;
            ClientSize = new Size(900, 560);
            Controls.Add(lblVenta);
            Controls.Add(dgvLibros);
            Controls.Add(btnDevolverTodo);
            Controls.Add(lblMotivoTitulo);
            Controls.Add(txtMotivo);
            Controls.Add(lblListaTitulo);
            Controls.Add(lblLista);
            Controls.Add(lblAjusteTitulo);
            Controls.Add(lblAjuste);
            Controls.Add(lblTotalTitulo);
            Controls.Add(lblTotal);
            Controls.Add(lblMedio);
            Controls.Add(btnRegistrar);
            Controls.Add(btnCancelar);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmDevolucion";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Devolución";
            ((System.ComponentModel.ISupportInitialize)dgvLibros).EndInit();
            ((System.ComponentModel.ISupportInitialize)errorProvider).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblVenta;
        private DataGridView dgvLibros;
        private Button btnDevolverTodo;
        private Label lblMotivoTitulo;
        private TextBox txtMotivo;
        private Label lblListaTitulo;
        private Label lblLista;
        private Label lblAjusteTitulo;
        private Label lblAjuste;
        private Label lblTotalTitulo;
        private Label lblTotal;
        private Label lblMedio;
        private Button btnRegistrar;
        private Button btnCancelar;
        private ErrorProvider errorProvider;
    }
}
