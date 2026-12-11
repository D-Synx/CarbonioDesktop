using System.Net.Http;
using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CarbonioDesktop;

internal sealed partial class MobileSession
{
    private const string AccountNs = "urn:zimbraAccount";
    private const string MailNs = "urn:zimbraMail";
    private const string NewSignature = "zimbraPrefDefaultSignatureId";
    private const string NoSignature = "11111111-1111-1111-1111-111111111111";
    private const string ReplySignature = "zimbraPrefForwardReplySignatureId";

    public async Task<List<AddressMatch>> Lookup(string query, CancellationToken token)
    {
        var result = await Soap("AutoComplete", new { _jsns = MailNs, name = query, t = "account", includeGal = 1 }, token);
        var matches = new List<AddressMatch>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Items(result, "match"))
        {
            if (!MailAddress.TryCreate(Text(entry, "email"), out var address) || !seen.Add(address.Address)) continue;
            bool group = entry.TryGetProperty("isGroup", out var flag) && flag.ToString() is "1" or "True" or "true";
            matches.Add(new AddressMatch(address.Address, Text(entry, "full") ?? Text(entry, "display") ?? address.DisplayName, group));
        }
        return matches;
    }

    public async Task<AddressMatch[]> DistributionLists(CancellationToken token)
    {
        var result = await Soap("GetAccountDistributionLists", new { _jsns = AccountNs, ownerOf = 1, memberOf = "all" }, token);
        return Items(result, "dl").Select(entry => new AddressMatch(Text(entry,"name") ?? "", Text(entry,"d") ?? "", true))
            .Where(item => MailAddress.TryCreate(item.Email, out _)).OrderBy(item => item.Email).ToArray();
    }

    public async Task<object> Signatures(CancellationToken token)
    {
        var result = await Soap("GetSignatures", new { _jsns = AccountNs }, token);
        var signatures = Items(result, "signature").Select(entry =>
        {
            string? Content(string type) => Items(entry, "content").Where(c => Text(c,"type") == type)
                .Select(c => Text(c,"_content")).FirstOrDefault();
            return new { id = Value(entry,"id"), name = Text(entry,"name"), html = Content("text/html"), plain = Content("text/plain") };
        }).Where(s => s.id != null).ToArray();
        var prefs = await Soap("GetPrefs", new { _jsns = AccountNs, pref = new[] {new { name = NewSignature }, new { name = ReplySignature }} }, token);
        string? Pref(string name) => Items(prefs,"pref").Where(p => Text(p,"name") == name).Select(p => Text(p,"_content")).FirstOrDefault() ??
            (prefs.TryGetProperty("_attrs",out var attrs) ? Text(attrs,name) : null);
        return new { signatures, newId = Pref(NewSignature), replyId = Pref(ReplySignature) };
    }

    public Task<JsonElement> SetDefaults(string newId, string replyId, CancellationToken token) =>
        Soap("ModifyPrefs", new { _jsns = AccountNs, pref = new[] {
            new { name = NewSignature, _content = newId.Length == 0 ? NoSignature : newId }, new { name = ReplySignature, _content = replyId.Length == 0 ? NoSignature : replyId }
        } }, token);

    public Task<JsonElement> DeleteSignature(string id, CancellationToken token) =>
        Soap("DeleteSignature", new { _jsns = AccountNs, signature = new { id } }, token);

    public async Task<string> SaveSignature(string? id, string name, string html, string plain, CancellationToken token)
    {
        var signature = new Dictionary<string, object> { ["name"] = name, ["content"] = new[] {
            new { type = "text/html", _content = html }, new { type = "text/plain", _content = plain }
        } };
        if (id != null) signature["id"] = id;
        var result = await Soap(id == null ? "CreateSignature" : "ModifySignature", new { _jsns = AccountNs, signature }, token);
        return id ?? Items(result,"signature").Select(s => Value(s,"id")).FirstOrDefault() ??
            throw new InvalidOperationException("Identifiant de signature absent. Recharge les signatures avant de réessayer.");
    }

    public async Task<string> Upload(string path, CancellationToken token)
    {
        using var file = File.OpenRead(path);
        return await UploadContent(file, Path.GetFileName(path), "application/octet-stream", token);
    }

    private async Task<string> UploadContent(Stream file, string name, string mediaType, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(server,"/service/upload?fmt=extended,raw&lbfums"));
        request.Content = new StreamContent(file);
        request.Content.Headers.ContentType = new(mediaType);
        string encoded = string.Concat(name.Select(c => c > 127 || c == '"' || char.IsControl(c)
            ? $"&#{(int)c:D4};" : c.ToString()));
        request.Content.Headers.ContentDisposition = new("attachment") { FileName = "\"" + encoded + "\"" };
        request.Headers.Add("X-Requested-With","XMLHttpRequest");
        using var response = await http.SendAsync(request,token);
        EnsureSuccess(response, "Le serveur a refusé la pièce jointe");
        string result = (await response.Content.ReadAsStringAsync(token)).Trim();
        var prefix = Regex.Match(result, @"^200,\s*'[^']*',\s*");
        if (prefix.Success)
        {
            using var json = JsonDocument.Parse(result[prefix.Length..]);
            if (json.RootElement.ValueKind == JsonValueKind.Array && json.RootElement.GetArrayLength() == 1 &&
                Text(json.RootElement[0],"aid") is { Length: > 0 } id && !id.Contains(',')) return id;
        }
        throw new InvalidOperationException("Carbonio n’a pas confirmé le dépôt de la pièce jointe.");
    }

    private async Task<(byte[] Bytes, string Type)> OutgoingImage(string source, CancellationToken token)
    {
        if (source.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
        {
            int comma = source.IndexOf(',');
            if (comma is > 10 and < 64 && source[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
            {
                byte[] bytes = Convert.FromBase64String(source[(comma + 1)..]);
                if (RasterType(bytes) is { } type) return (bytes, type);
            }
        }
        else if (Uri.TryCreate(source, UriKind.Absolute, out var url))
        {
            if (server.IdnHost == "carbonio.cr-reunion.fr" && url.GetLeftPart(UriPartial.Authority) == "https://carbonio.cr-reunion.fr")
            {
                string? resource = url.AbsolutePath switch {
                    "/static/custom/mail_trait24v3.png" => "CarbonioDesktop.Theme.mail_trait24v3.png",
                    "/static/custom/mail_logo24v3.jpg" => "CarbonioDesktop.Theme.mail_logo24v3.jpg",
                    "/static/custom/logo_clair_2.png" => "CarbonioDesktop.RegionLogo.png",
                    _ => null
                };
                if (resource != null && typeof(MobileSession).Assembly.GetManifestResourceStream(resource) is { } asset)
                {
                    using (asset)
                    using (var buffer = new MemoryStream())
                    {
                        asset.CopyTo(buffer);
                        var bytes = buffer.ToArray();
                        if (RasterType(bytes) is { } type) return (bytes, type);
                    }
                }
            }
            if (await ReadMailboxImage(url, token) is { } image) return image;
        }
        throw new InvalidOperationException("Impossible de joindre une image intégrée. Vérifie le logo dans la signature puis réessaie.");
    }

    public async Task SubmitMail(bool save, List<Recipient> recipients, string subject, string body, string html,
        string requestId, string? replyTo, string? draftId, string[] uploads, string[] parts, List<OutgoingImageRef> images, CancellationToken token)
    {
        object htmlPart = new { ct = "text/html", content = new { _content = html } };
        if (!save && images.Count > 0)
        {
            var related = new List<object> { htmlPart };
            long totalBytes = 0;
            foreach (var image in images)
            {
                var (bytes, type) = await OutgoingImage(image.Source, token);
                totalBytes += bytes.Length;
                if (totalBytes > 24 * 1024 * 1024) throw new FormatException("Les images intégrées dépassent 24 Mio.");
                using var stream = new MemoryStream(bytes, false);
                string aid = await UploadContent(stream, $"image-{related.Count}.{type[6..]}", type, token);
                related.Add(new { ct = type, ci = $"<{image.Cid}>", attach = new { aid } });
            }
            htmlPart = new { ct = "multipart/related", mp = related };
        }
        var message = new Dictionary<string, object> {
            ["e"] = recipients.Select(r => new { a = r.Address, t = r.Kind }).ToArray(),
            ["su"] = new { _content = subject }, ["mp"] = new[] { new { ct = "multipart/alternative", mp = new object[] {
                new { ct = "text/plain", content = new { _content = body } }, htmlPart
            } } }
        };
        if (draftId != null) message[save ? "id" : "did"] = draftId;
        if (replyTo != null) { message["origid"] = replyTo; message["rt"] = "r"; }
        var attach = new Dictionary<string,object>();
        if (uploads.Length > 0) attach["aid"] = string.Join(",", uploads);
        if (parts.Length > 0) attach["mp"] = parts.Select(part => new { mid = draftId, part, requiresSmartLinkConversion = false }).ToArray();
        if (attach.Count > 0) message["attach"] = attach;
        if (save)
            await Soap("SaveDraft", new { _jsns = MailNs, m = message }, token);
        else
            await Soap("SendMsg", new { _jsns = MailNs, suid = requestId, m = message }, token);
    }
}

internal sealed record AddressMatch(string Email, string Name, bool Group);

internal sealed record OutgoingImageRef(string Cid, string Source);
