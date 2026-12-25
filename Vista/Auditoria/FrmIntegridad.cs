using Modelo;
using Vista.Comun;

namespace Vista.Auditoria
{
    /// <summary>Problemas que encontró "Verificar integridad": qué registros de auditoría se cambiaron o borraron por fuera del programa.</summary>
    public sealed class FrmIntegridad : Form
    {
        public FrmIntegridad(IntegridadAuditoriaDTO resultado)
        {
            string resumen = Resumen(resultado);
            Text = "Integridad de la auditoría";
            Name = nameof(FrmIntegridad);
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1000, 520);
            MinimumSize = new Size(760, 380);
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.75F);

            var lblTitulo = new Label
            {
                Text = resumen, Dock = DockStyle.Top, Height = 38, ForeColor = Color.Firebrick, Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
            };
            var lblNota = new Label
            {
                Text = Nota(resultado) + "\nEl programa no puede recuperar el dato original: búsquelo en un resguardo anterior.",
                Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(960, 0), Padding = new Padding(8, 0, 8, 8),
            };
            var dgv = new DataGridView { Dock = DockStyle.Fill };
            GrillaHelper.ConfigurarListado(dgv);
            GrillaHelper.Columna(dgv, nameof(ProblemaIntegridadDTO.Registro), "Registro", 120);
            GrillaHelper.Columna(dgv, nameof(ProblemaIntegridadDTO.Numero), "N.º", 50);
            GrillaHelper.Columna(dgv, nameof(ProblemaIntegridadDTO.Problema), "Problema", 130);
            GrillaHelper.Columna(dgv, nameof(ProblemaIntegridadDTO.Detalle), "Detalle", 260);
            // El detalle es la prueba: se ve entero, en los renglones que haga falta.
            dgv.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            dgv.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            dgv.DataSource = resultado.Problemas;

            var btnImprimir = new Button { Text = "Imprimir", AutoSize = true, MinimumSize = new Size(0, 32) };
            var btnCerrar = new Button { Text = "Cerrar", AutoSize = true, MinimumSize = new Size(0, 32), DialogResult = DialogResult.Cancel };
            btnImprimir.Click += (_, _) => ImpresorGrilla.Previsualizar(this, dgv, Text, resumen, Text, null);
            var acciones = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8, 6, 8, 6) };
            acciones.Controls.AddRange(new Control[] { btnCerrar, btnImprimir });
            CancelButton = btnCerrar;

            Controls.Add(dgv);
            Controls.Add(lblNota);
            Controls.Add(lblTitulo);
            Controls.Add(acciones);
        }

        public static string Resumen(IntegridadAuditoriaDTO r) =>
            $"Se revisaron {r.Revisados} registros: " + r.Problemas.Count switch { 0 => "no hay problemas.", 1 => "hay 1 problema.", var n => $"hay {n} problemas." };

        /// <summary>Desde cuándo se puede asegurar algo y si una restauración explica que falten registros.</summary>
        public static string Nota(IntegridadAuditoriaDTO r) => string.Join("\n", new[]
        {
            r.ProtegidoDesde is { } desde ? $"Protegidos desde el {desde:dd/MM/yyyy HH:mm}. No se puede saber si algo se cambió antes de esa fecha." : null,
            r.Restauracion is { } restauracion ? restauracion + " Lo registrado después de ese resguardo ya no está en la base." : null,
        }.Where(l => l != null));
    }
}
