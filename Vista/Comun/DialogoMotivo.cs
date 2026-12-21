namespace Vista.Comun
{
    /// <summary>Diálogo mínimo para pedir el motivo de una anulación (obligatorio, de 5 a 250 caracteres).</summary>
    internal static class DialogoMotivo
    {
        /// <returns>El motivo, o null si el usuario cancela.</returns>
        public static string? Pedir(IWin32Window owner, string titulo)
        {
            using var dlg = new Form
            {
                Text = titulo,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ClientSize = new Size(460, 210),
                ShowInTaskbar = false,
            };
            var lbl = new Label { Text = "Motivo de la anulación (obligatorio, mínimo 5 caracteres):", Location = new Point(12, 12), AutoSize = true };
            var txt = new TextBox { Location = new Point(12, 40), Size = new Size(436, 100), Multiline = true, MaxLength = 250 };
            var btnOk = new Button { Text = "Continuar", Location = new Point(262, 160), Size = new Size(90, 34), DialogResult = DialogResult.OK, Enabled = false };
            var btnCancel = new Button { Text = "Cancelar", Location = new Point(358, 160), Size = new Size(90, 34), DialogResult = DialogResult.Cancel };
            txt.TextChanged += (_, _) => btnOk.Enabled = txt.Text.Trim().Length >= 5;
            dlg.Controls.AddRange(new Control[] { lbl, txt, btnOk, btnCancel });
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;

            return dlg.ShowDialog(owner) == DialogResult.OK ? txt.Text.Trim() : null;
        }
    }
}
