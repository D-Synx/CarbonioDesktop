using System.Net.Mail;
using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;

namespace CarbonioDesktop;

internal sealed partial class DesktopWindow
{
    private readonly Dictionary<string,string> chosenFiles = new();

    private async Task ComposeRequest(JsonElement input, int rpc, WebView2 view)
    {
        var active = session;
        object? value = null;
        string? error = null;
        try
        {
            if (active == null) throw new InvalidOperationException("La session est fermée.");
            var token = lifetime.Token;
            var action = Required(input,"action",40);
            if (action is not ("files" or "forgetFiles")) await CheckActiveSession(active,token);
            switch (action)
            {
                case "calendarFile":
                    var calendar = Required(input,"calendar",32000);
                    using (var picker = new SaveFileDialog { Filter = "Agenda iCalendar (*.ics)|*.ics", FileName = "evenement.ics" })
                        if (picker.ShowDialog(this) == DialogResult.OK)
                            await File.WriteAllTextAsync(picker.FileName,calendar,token);
                    break;
                case "planDetail":
                    value = await active.OpenMail(Id(input,"id"),token);
                    break;
                case "indexPart":
                    value = await active.IndexPart(Id(input,"id"), Required(input,"part",64), Required(input,"name",512),token);
                    break;
                case "alertPage":
                    int offset = input.GetProperty("offset").GetInt32();
                    if (offset < 0) throw new FormatException("Page invalide.");
                    value = await active.ReadAlertPage(Id(input,"folder"),offset,token);
                    break;
                case "lookup":
                    value = await active.Lookup(Required(input,"query",256),token);
                    break;
                case "groups":
                    value = await active.DistributionLists(token);
                    break;
                case "signatures":
                    value = await active.Signatures(token);
                    break;
                case "defaults":
                    await active.SetDefaults(Optional(input,"newId",128) ?? "", Optional(input,"replyId",128) ?? "", token);
                    break;
                case "saveSignature":
                    value = await active.SaveSignature(Optional(input,"id",128), Required(input,"name",256),
                        Optional(input,"html",200000) ?? "", Optional(input,"plain",100000) ?? "", token);
                    break;
                case "deleteSignature":
                    await active.DeleteSignature(Id(input,"id"),token);
                    break;
                case "files":
                    using (var dialog = new OpenFileDialog { Multiselect = true, Title = "Joindre des fichiers" })
                    {
                        if (dialog.ShowDialog(this) != DialogResult.OK) { value = Array.Empty<object>(); break; }
                        if (chosenFiles.Count + dialog.FileNames.Length > 40)
                            throw new FormatException("Un message peut contenir jusqu’à 40 fichiers ajoutés.");
                        value = dialog.FileNames.Select(path => {
                            string key = Guid.NewGuid().ToString("N");
                            chosenFiles[key] = path;
                            return new { key, name = Path.GetFileName(path) };
                        }).ToArray();
                    }
                    break;
                case "forgetFiles":
                    foreach (var key in Keys(input,"keys")) chosenFiles.Remove(key);
                    break;
                default: throw new FormatException("Commande de rédaction inconnue.");
            }
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or JsonException or InvalidOperationException or
            OperationCanceledException or IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        {
            if (ex is MailServerException { Status: System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden }) verifyAfter = DateTime.MinValue;
            error = ex is InvalidOperationException or FormatException ? ex.Message : "Impossible de joindre Carbonio. Réessaie.";
        }
        if (!IsDisposed && ReferenceEquals(active,session) && ReferenceEquals(view,browser))
            Post("rpc", new { rpc, value, error });
    }

    private static string[] Keys(JsonElement input,string name) =>
        input.TryGetProperty(name,out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(v => v.GetString() ?? "").Distinct().ToArray() : [];

    private async Task Submit(JsonElement input, bool save, CancellationToken token)
    {
        var recipients = new List<Recipient>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (field,kind) in new[] { ("to","t"), ("cc","c"), ("bcc","b") })
        {
            foreach (string text in (Optional(input,field,4000) ?? "").Split([',',';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!MailAddress.TryCreate(text, out var address))
                    throw new FormatException($"Adresse invalide dans le champ {field switch { "to" => "À", "cc" => "Cc", _ => "Cci" }}.");
                if (seen.Add(address.Address)) recipients.Add(new Recipient(kind,"",address.Address));
            }
        }
        if ((!save && recipients.Count == 0) || recipients.Count > 30)
            throw new FormatException("L’envoi nécessite entre 1 et 30 destinataires.");
        string requestId = Required(input,"requestId",40);
        if (!Guid.TryParse(requestId,out _)) throw new FormatException("Identifiant d’envoi invalide.");
        string? draftId = Optional(input,"draftId",128);
        string[] parts = Keys(input,"parts");
        if ((draftId != null || parts.Length != 0) && (openMessage?.EditableDraft != true ||
            openMessage.Id != draftId || parts.Any(part => !openMessage.Attachments.Any(a => a.Part == part))))
            throw new FormatException("Rouvre le brouillon pour le modifier.");
        var images = new List<OutgoingImageRef>();
        if (!save && input.TryGetProperty("inlineImages", out var descriptors))
        {
            if (descriptors.ValueKind != JsonValueKind.Array || descriptors.GetArrayLength() > 40)
                throw new FormatException("Un message peut contenir jusqu’à 40 images intégrées.");
            foreach (var entry in descriptors.EnumerateArray())
            {
                string cid = Required(entry, "cid", 128);
                if (cid != $"image-{images.Count + 1}.{requestId}@carbonio-desktop")
                    throw new FormatException("Identifiant d’image invalide.");
                images.Add(new OutgoingImageRef(cid, Required(entry, "source", 16 * 1024 * 1024)));
            }
        }
        var uploads = new List<string>();
        var active = Session();
        foreach (string key in Keys(input,"keys"))
        {
            if (!chosenFiles.TryGetValue(key,out var path)) throw new FormatException("Sélectionne à nouveau la pièce jointe.");
            uploads.Add(await active.Upload(path,token));
        }
        await active.SubmitMail(save, recipients, Optional(input,"subject",1000) ?? "", Optional(input,"body",300000) ?? "",
            Optional(input,"html",600000) ?? "", requestId, Optional(input,"replyTo",128), draftId, uploads.ToArray(), parts, images, token);
    }
}
