namespace CarbonioDesktop;

internal sealed class OtpDialog : Form
{
    private readonly ComboBox methods = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = nameof(OtpMethod.Label) };
    private readonly TextBox code = new() { Dock = DockStyle.Top, PlaceholderText = "Code de vérification", AccessibleName = "Code de vérification", MaxLength = 32, UseSystemPasswordChar = true };
    public string Method => ((OtpMethod)methods.SelectedItem!).Id;
    public string Code => code.Text.Trim();

    public OtpDialog(IReadOnlyList<OtpMethod> choices)
    {
        Text = "Validation en deux étapes";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(420, 160);
        Padding = new Padding(18);

        var label = new Label { Text = "Choisis ton authentificateur et saisis le code.", Dock = DockStyle.Top };
        methods.AccessibleName = "Authentificateur";
        methods.Items.AddRange(choices.Cast<object>().ToArray());
        methods.SelectedIndex = 0;
        var confirm = new Button { Text = "Valider", AutoSize = true, Enabled = false, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Annuler", AutoSize = true, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(confirm);
        code.TextChanged += (_, _) => confirm.Enabled = Code.Length > 0;
        AcceptButton = confirm;
        CancelButton = cancel;
        Controls.Add(buttons);
        Controls.Add(code);
        Controls.Add(methods);
        Controls.Add(label);
    }
}
