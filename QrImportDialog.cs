using System.Runtime.InteropServices;
using ZXing;
using ZXing.Common;
using ZXing.Windows.Compatibility;

namespace CarbonioDesktop;

internal sealed class QrImportDialog : Form
{
    private readonly TextBox qrText = new()
    {
        Dock = DockStyle.Fill,
        MaxLength = CarbonioQr.MaxTextLength,
        PlaceholderText = "Texte du QR code Carbonio",
        AccessibleName = "Texte du QR code Carbonio",
        UseSystemPasswordChar = true
    };
    private readonly Label error = new() { AutoSize = true, ForeColor = Color.Firebrick };

    public CarbonioQrCredentials? Credentials { get; private set; }

    public QrImportDialog()
    {
        Text = "Connexion Carbonio par QR";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;

        var readText = new Button { Text = "Lire le texte", AutoSize = true };
        var openImage = new Button { Text = "Choisir une image…", AutoSize = true };
        var cancel = new Button { Text = "Annuler", AutoSize = true, DialogResult = DialogResult.Cancel };
        readText.Click += (_, _) => ReadQrText(qrText.Text);
        openImage.Click += (_, _) => ReadImage();
        AcceptButton = readText;
        CancelButton = cancel;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.Add(readText);
        buttons.Controls.Add(openImage);
        buttons.Controls.Add(cancel);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(18)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.Controls.Add(new Label
        {
            Text = "Colle le QR Carbonio ou sélectionne son image pour te connecter.",
            AutoSize = true
        }, 0, 0);
        layout.Controls.Add(qrText, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        layout.Controls.Add(error, 0, 3);
        Controls.Add(layout);
        ClientSize = new Size(535, 155);
        ActiveControl = qrText;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        qrText.Clear();
        base.OnFormClosed(e);
    }

    private void ReadImage()
    {
        using var picker = new OpenFileDialog
        {
            Title = "Sélectionner l’image du QR code",
            Filter = "Images PNG, JPEG ou BMP|*.png;*.jpg;*.jpeg;*.bmp",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            using var file = File.OpenRead(picker.FileName);
            if (file.Length > 20 * 1024 * 1024)
            {
                error.Text = "Choisis une image de moins de 20 Mo.";
                return;
            }

            using var image = Image.FromStream(file);
            if ((long)image.Width * image.Height > 16_000_000)
            {
                error.Text = "L’image est trop grande. Recadre-la autour du QR code.";
                return;
            }

            using var bitmap = new Bitmap(image);
            var reader = new BarcodeReader
            {
                AutoRotate = true,
                Options = new DecodingOptions
                {
                    TryHarder = true,
                    PossibleFormats = [BarcodeFormat.QR_CODE]
                }
            };
            var results = reader.DecodeMultiple(bitmap);
            if (results is not { Length: 1 })
            {
                error.Text = "Choisis une image nette avec un seul QR code.";
                return;
            }

            ReadQrText(results[0].Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                                   ArgumentException or ExternalException or OutOfMemoryException)
        {
            error.Text = "Impossible de lire cette image.";
        }
    }

    private void ReadQrText(string input)
    {
        var parsed = CarbonioQr.Read(input);
        if (parsed is null)
        {
            error.Text = "QR Carbonio invalide ou serveur HTTPS introuvable.";
            return;
        }

        Credentials = parsed;
        DialogResult = DialogResult.OK;
        Close();
    }
}
