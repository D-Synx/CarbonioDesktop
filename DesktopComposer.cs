using System.Net.Mail;
using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;

namespace CarbonioDesktop;

internal sealed partial class DesktopWindow
{
    private readonly Dictionary<string,string> chosenFiles = new();

    private CancellationTokenSource? writingDownload;
    private CancellationTokenSource? writingInference;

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
            if (action is not ("files" or "forgetFiles" or "writingState" or "writingInstall" or "writingCancel" or "writingRemove" or "writingGenerate" or "dailyNotification" or "piperState" or "piperInstall" or "piperSpeak")) await CheckActiveSession(active,token);
            switch (action)
            {
                case "piperState":
                    value = PiperVoice.Installed;
                    break;
                case "piperInstall":
                    try { await PiperVoice.Install(token); }
                    catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or IOException or OperationCanceledException)
                    { throw new InvalidOperationException("Téléchargement de Piper impossible. Vérifiez la connexion et l’espace disque.", ex); }
                    value = PiperVoice.Installed;
                    break;
                case "piperSpeak":
                    try { await PiperVoice.Speak(Required(input, "message", 700), () => ReferenceEquals(active, session), token); }
                    catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or OperationCanceledException)
                    { throw new InvalidOperationException("Lecture Piper indisponible.", ex); }
                    break;
                case "dailyNotification":
                    string reminder = Required(input,"message",240);
                    reminderNotification ??= new NotifyIcon { Icon = defaultIcon ?? SystemIcons.Application, Visible = true };
                    reminderNotification.ShowBalloonTip(8000, "Rappel Carbonio", reminder, ToolTipIcon.Info);
                    break;
                case "writingState":
                    value = new { installed = WritingModel.Installed, downloading = writingDownload != null };
                    break;
                case "writingCancel":
                    writingDownload?.Cancel();
                    break;
                case "writingRemove":
                    if (writingDownload != null || writingInference != null)
                        throw new InvalidOperationException("Attends la fin du téléchargement ou de la rédaction.");
                    if (File.Exists(WritingModel.ModelPath)) File.Delete(WritingModel.ModelPath);
                    break;
                case "writingInstall":
                    if (writingDownload != null) throw new InvalidOperationException("Téléchargement déjà en cours.");
                    using (var download = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        writingDownload = download;
                        try { await WritingModel.Install(new Progress<int>(p => Post("writingProgress",p)),download.Token); }
                        catch (OperationCanceledException) { throw new InvalidOperationException("Téléchargement interrompu. Tu peux le relancer."); }
                        finally { writingDownload = null; }
                    }
                    break;
                case "writingGenerate":
                    if (writingInference != null) throw new InvalidOperationException("Une rédaction est déjà en cours.");
                    string system = Required(input, "instruction", 2000);
                    string request = Required(input, "request", 8000);
                    using (var inference = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        writingInference = inference;
                        try
                        {
                            value = await Task.Run(() => WritingModel.Generate(system, request, inference.Token), inference.Token);
                        }
                        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or TypeInitializationException)
                        {
                            throw new InvalidOperationException("Le moteur de rédaction est indisponible sur ce poste.", ex);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException and not InvalidOperationException)
                        {
                            throw new InvalidOperationException("Le moteur local de rédaction n’a pas pu générer le texte.", ex);
                        }
                        finally { writingInference = null; }
                    }
                    break;
                case "calendarFile":
                    var calendar = Required(input,"calendar",32000);
                    using (var picker = new SaveFileDialog { Filter = "Agenda iCalendar (*.ics)|*.ics", FileName = "evenement.ics" })
                        if (picker.ShowDialog(this) == DialogResult.OK)
                            await File.WriteAllTextAsync(picker.FileName,calendar,token);
                    break;
                case "planDetail":
                    value = await active.OpenMail(Id(input,"id"),token);
                    break;
                case "downloadPart":
                    string mailId = Id(input,"id");
                    string mimePart = Required(input,"part",64);
                    string attachmentName = Required(input,"name",512);
                    using (var picker = new SaveFileDialog { FileName = Path.GetFileName(attachmentName), Title = "Enregistrer la pièce jointe" })
                        if (picker.ShowDialog(this) == DialogResult.OK)
                            await active.SavePart(mailId,mimePart,picker.FileName,token);
                    break;
                case "previewPart":
                    await PreviewAttachment(active, view, Id(input,"id"), Required(input,"part",64), Required(input,"name",512),token);
                    break;
                case "thumbnailPart":
                    value = await AttachmentThumbnail(active, Id(input,"id"), Required(input,"part",64), token);
                    break;
                case "indexPart":
                    value = await active.IndexPart(Id(input,"id"), Required(input,"part",64), Required(input,"name",512),token);
                    break;
                case "alertPage":
                    int offset = input.GetProperty("offset").GetInt32();
                    if (offset < 0) throw new FormatException("Page invalide.");
                    value = await active.ReadAlertPage(Id(input,"folder"),offset,token);
                    break;
                case "assistantSearch":
                    var terms = Required(input,"query",160);
                    var phrase = new string(terms.Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c) || "@._-".Contains(c)).ToArray()).Trim();
                    if (phrase.Length < 2) throw new FormatException("Précise les mots à rechercher.");
                    string query = string.Join(" ", phrase.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                        .Select(word => "\"" + word + "\""));
                    value = await active.ReadMail(Id(input,"folder"), query, 0, token);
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
            error = ex is InvalidOperationException or FormatException or InvalidDataException
                ? ex.Message
                : input.TryGetProperty("action", out var actionName) && actionName.ValueEquals("writingInstall")
                    ? "Téléchargement impossible. Vérifie ta connexion et l’espace disque, puis réessaie."
                    : "Impossible de joindre Carbonio. Réessaie.";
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

