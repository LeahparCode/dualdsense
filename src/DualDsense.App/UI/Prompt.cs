namespace DualDsense.App.UI;

/// <summary>Caixa simples para pedir um texto (ex.: nome do perfil).</summary>
internal static class Prompt
{
    public static string? Show(IWin32Window owner, string title, string message, string initial)
    {
        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Theme.Body,
            AutoScaleMode = AutoScaleMode.Dpi,
            ClientSize = new Size(380, 140),
        };

        var label = Theme.Label(message);
        label.Location = new Point(16, 16);
        var input = new TextBox
        {
            Text = initial,
            Location = new Point(16, 44),
            Width = 348,
            BackColor = Theme.Background,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            MaxLength = 40,
            AccessibleName = message,
        };
        var ok = Theme.Button("Salvar", primary: true);
        ok.DialogResult = DialogResult.OK;
        ok.Location = new Point(196, 92);
        var cancel = Theme.Button("Cancelar");
        cancel.DialogResult = DialogResult.Cancel;
        cancel.Location = new Point(286, 92);

        form.Controls.AddRange([label, input, ok, cancel]);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        form.HandleCreated += (_, _) => Theme.UseDarkTitleBar(form.Handle);
        input.SelectAll();

        return form.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrWhiteSpace(input.Text) ? input.Text.Trim() : null;
    }
}
