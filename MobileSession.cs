using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace CarbonioDesktop;

internal sealed partial class MobileSession : IDisposable
{
    private static readonly object[] SpamHeaders = [new { n = "X-Spam-Flag" }, new { n = "X-Spam-Status" }];

    private static bool HasSpamWarning(JsonElement message)
    {
        foreach (var header in Items(message, "header"))
        {
            string? name = Text(header, "n");
            if (!(string.Equals(name, "X-Spam-Flag", StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(name, "X-Spam-Status", StringComparison.OrdinalIgnoreCase))) continue;
            var verdict = Text(header, "_content")?.TrimStart().Split([',', ' ', '\t', '\r', '\n'], 2)[0];
            if (string.Equals(verdict, "yes", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private const string ClientName = "CarbonioDesktop/0.5.0-preview.8 (Windows)";
    private readonly Uri server;
    public string ServerHost => server.IsDefaultPort ? server.IdnHost : server.Authority;
    private readonly HttpClient http;
    private int apiVersion;
    private string inboxQuery = "inid:\"2\"";
    private string? account;
    private CookieContainer? cookies;
    private readonly string deviceId;
    private CarbonioQrCredentials? remembered;

    public MobileSession(Uri server) : this(server, new CookieContainer(), Guid.NewGuid().ToString("N"))
    {
    }

    private MobileSession(Uri server, CookieContainer cookies, string deviceId)
        : this(server, new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = true,
            CookieContainer = cookies,
            AutomaticDecompression = DecompressionMethods.All
        }), deviceId)
    {
        this.cookies = cookies;
    }

    internal MobileSession(Uri server, HttpClient http, string? deviceId = null)
    {
        if (!server.IsAbsoluteUri || server.Scheme != Uri.UriSchemeHttps ||
            server.UserInfo.Length != 0 || server.AbsolutePath != "/" ||
            server.Query.Length != 0 || server.Fragment.Length != 0)
            throw new ArgumentException("Adresse HTTPS du serveur requise.", nameof(server));

        this.server = server;
        this.http = http;
        this.deviceId = deviceId ?? Guid.NewGuid().ToString("N");
        http.Timeout = TimeSpan.FromSeconds(25);
        http.MaxResponseContentBufferSize = 2 * 1024 * 1024;
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        http.DefaultRequestHeaders.UserAgent.ParseAdd(ClientName);
        http.DefaultRequestHeaders.Add("X-Service", "MobileApp");
        http.DefaultRequestHeaders.Add("X-Device-Model", "Windows");
        http.DefaultRequestHeaders.Add("X-Device-Id", this.deviceId);
    }

    public static MobileSession Resume(SavedSession saved)
    {
        if (saved.Version is < 1 or > 3 || !Guid.TryParseExact(saved.Device, "N", out _))
            throw new InvalidDataException("Session enregistrée invalide.");

        var jar = new CookieContainer();
        foreach (var item in saved.Cookies.Where(c => c.Expires == DateTime.MinValue || c.Expires.ToUniversalTime() > DateTime.UtcNow))
        {
            var cookie = new Cookie(item.Name, item.Value, item.Path)
            {
                Secure = true,
                HttpOnly = true,
                Expires = item.Expires,
                Domain = item.Domain
            };
            jar.Add(saved.Server, cookie);
        }

        return new MobileSession(saved.Server, jar, saved.Device) {
            apiVersion = saved.Version,
            remembered = string.IsNullOrEmpty(saved.Username) || string.IsNullOrEmpty(saved.MobileKey)
                ? null : new CarbonioQrCredentials(saved.Server, saved.Username, saved.MobileKey)
        };
    }

    public SavedSession? Snapshot()
    {
        if (account is null || cookies is null)
            return null;

        var entries = cookies.GetAllCookies().Cast<Cookie>()
            .Where(cookie => !cookie.Expired && cookie.Name is ("ZM_AUTH_TOKEN" or "ZX_AUTH_TOKEN"))
            .Select(cookie => new SavedCookie(cookie.Name, cookie.Value, cookie.Path, cookie.Domain, cookie.Expires))
            .ToArray();
        return entries.Length == 0 && remembered == null ? null :
            new SavedSession(server, apiVersion, deviceId, entries, remembered?.Username, remembered?.Password, account);
    }

    public async Task<string> RestoreAccount(string? expectedAccount,
        Func<IReadOnlyList<OtpMethod>, CancellationToken, Task> validateOtp, CancellationToken token)
    {
        string confirmed;
        try { confirmed = await VerifyAccount(token); }
        catch (MailServerException ex) when (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            if (remembered == null)
                throw new InvalidOperationException("La session a expiré. Importe ton QR une fois pour mémoriser sa clé sur ce poste.");
            var methods = await BeginLogin(remembered, token);
            if (methods != null) await validateOtp(methods, token);
            confirmed = await VerifyAccount(token);
        }
        if (expectedAccount != null && !string.Equals(expectedAccount, confirmed, StringComparison.OrdinalIgnoreCase))
        {
            account = null;
            throw new InvalidOperationException("Le compte confirmé a changé. Reconnecte-toi avec ton QR.");
        }
        return confirmed;
    }

    public async Task<IReadOnlyList<OtpMethod>?> BeginLogin(CarbonioQrCredentials credential, CancellationToken token)
    {
        if (credential.Server != server)
            throw new InvalidOperationException("Le QR correspond à un autre serveur.");

        using var capabilitiesResponse = await http.GetAsync(new Uri(server, "/zx/auth/supported"), token);
        EnsureSuccess(capabilitiesResponse, "Le serveur ne fournit pas son service d’authentification mobile");
        using var capabilities = await ReadJson(capabilitiesResponse, token);
        var root = capabilities.RootElement;
        if (!root.TryGetProperty("minApiVersion", out var min) || !min.TryGetInt32(out int minimum) ||
            !root.TryGetProperty("maxApiVersion", out var max) || !max.TryGetInt32(out int maximum) ||
            minimum < 1 || maximum < minimum || minimum > 3)
            throw new InvalidOperationException("La version de l’API mobile n’est pas compatible.");

        if (!root.TryGetProperty("authMethods", out var methods) || methods.ValueKind != JsonValueKind.Array ||
            !methods.EnumerateArray().Any(method => method.ValueKind == JsonValueKind.String && method.ValueEquals("password")))
            throw new InvalidOperationException("Le serveur n’annonce pas la connexion mobile par mot de passe.");

        apiVersion = Math.Min(3, maximum);
        using var reply = await PostJson(AuthUri("login"), new
        {
            auth_method = "password",
            user = credential.Username,
            password = credential.Password
        }, token);
        EnsureSuccess(reply, "Le serveur a refusé la connexion avec ce QR");
        using var login = await ReadJson(reply, token);
        remembered = credential;

        if (login.RootElement.TryGetProperty("2FA", out var secondFactor) && secondFactor.ValueKind == JsonValueKind.True)
        {
            var choices = ReadOtpMethods(login.RootElement);
            if (choices.Count == 0)
                throw new InvalidOperationException("Le serveur exige une validation supplémentaire sans proposer de méthode compatible.");
            return choices;
        }

        return null;
    }

    public async Task CompleteSecondFactor(string method, string code, CancellationToken token)
    {
        using var reply = await PostJson(AuthUri("otp/validate"), new
        {
            id = method,
            code,
            unsecure_device = true
        }, token);
        EnsureSuccess(reply, "Le serveur a refusé le code de validation");
    }

    public async Task<string> VerifyAccount(CancellationToken token)
    {
        using var reply = await http.GetAsync(AuthUri("myself"), token);
        EnsureSuccess(reply, "Le serveur n’a pas confirmé la session mobile");
        using var profile = await ReadJson(reply, token);
        var root = profile.RootElement;
        var confirmedAddress = root.TryGetProperty("user", out var user)
            ? Text(user, "primaryEmail")
            : Text(root, "primaryEmail");
        account = string.IsNullOrWhiteSpace(confirmedAddress) ? null : confirmedAddress;
        return account is null
            ? throw new InvalidOperationException("Le serveur n’a pas fourni l’identité du compte connecté.")
            : account;
    }

    public async Task<object> ReadAlertPage(int offset, CancellationToken token)
    {
        var result = await Soap("Search", new
        {
            _jsns = "urn:zimbraMail", query = "in:anywhere -in:junk -in:trash -in:drafts -in:sent",
            types = "message", sortBy = "dateDesc", limit = 30, offset, recip = "0",
            fetch = "all", read = 0, max = 1600, html = 0
        }, token);
        var messages = Items(result, "m").Select(hit => {
            var sender = GetAddress(hit, "f");
            var part = BodyParts(hit).FirstOrDefault(p => MediaType(p) == "text/plain");
            return new { id = Value(hit,"id"), folderId = Value(hit,"l"), sender = sender.Name,
                address = sender.Email, subject = Text(hit,"su") ?? "", date = Date(hit),
                content = Text(part,"content") ?? Text(hit,"fr") ?? "" };
        }).ToArray();
        return new { messages, more = result.TryGetProperty("more",out var more) &&
            (more.ValueKind == JsonValueKind.True || more.ToString() == "1") };
    }

    public async Task<MailPage> ReadMail(string folder, string filter, int offset, CancellationToken token,
        string sortBy = "dateDesc", string criteria = "")
    {
        const int pageSize = 40;
        string query = folder == "2" ? inboxQuery : "inid:\"" + folder + "\"";
        foreach (var choice in criteria.Split(',',StringSplitOptions.RemoveEmptyEntries).Distinct())
            query += choice switch {
                "unread" => " is:unread", "flagged" => " is:flagged",
                "important" => " priority:high", "attachment" => " has:attachment",
                _ => throw new FormatException("Filtre de messages inconnu.")
            };
        if (filter.Length > 0)
            query += " (" + filter + ")";
        if (sortBy is not ("dateAsc" or "dateDesc" or "nameAsc" or "nameDesc" or "rcptAsc" or "rcptDesc" or "subjAsc" or "subjDesc"))
            throw new FormatException("Ordre de tri inconnu.");

        var result = await Soap("Search", new
        {
            _jsns = "urn:zimbraMail", query, types = "message", sortBy,
            // Carbonio only includes requested headers on expanded search hits.
            limit = pageSize, offset, recip = "2", fetch = "all", read = 0, max = 1, header = SpamHeaders
        }, token);
        var inbox = new List<InboxMessage>();
        foreach (var message in Items(result, "m"))
        {
            string? id = Value(message, "id");
            if (id is null)
                continue;
            var sender = GetAddress(message, folder == "5" ? "t" : "f");
            inbox.Add(new InboxMessage(id, sender.Name, sender.Email, Text(message, "su") ?? "(Sans objet)",
                Text(message, "fr") ?? "", (Text(message, "f") ?? "").Contains('u'), Date(message), Value(message,"l"), HasSpamWarning(message)));
        }

        bool more = result.TryGetProperty("more", out var hasMore) &&
            (hasMore.ValueKind == JsonValueKind.True || hasMore.ToString() == "1");
        List<JunkSender> junkSenders = [];
        bool lookupFailed = false;
        if (folder == "2" && inbox.Count > 0)
        {
            try
            {
                var junk = await Soap("Search", new
                {
                    _jsns = "urn:zimbraMail", query = "inid:\"4\"", types = "message",
                    sortBy = "dateDesc", limit = 200, recip = "0", read = 0
                }, token);
                foreach (var hit in Items(junk, "m"))
                {
                    var sender = GetAddress(hit, "f");
                    junkSenders.Add(new(sender.Name, sender.Email));
                }
            }
            catch (Exception ex) when (!token.IsCancellationRequested &&
                ex is HttpRequestException or InvalidOperationException or OperationCanceledException or JsonException)
            {
                lookupFailed = true;
            }
        }
        return new MailPage(inbox, offset, more, junkSenders, lookupFailed);
    }

    public async Task<IReadOnlyList<MailFolder>> ReadFolders(CancellationToken token)
    {
        var result = await Soap("GetFolder", new { _jsns = "urn:zimbraMail" }, token);
        var folders = new List<MailFolder>();
        var aliases = new Dictionary<string, long>();
        void Visit(JsonElement parent, string? visibleParent, bool atRoot)
        {
            foreach (var folder in Items(parent, "folder"))
            {
                string? id = Value(folder, "id"), name = Text(folder, "name");
                string? nextParent = visibleParent;
                if (id != null && name != null && Text(folder, "view") is (null or "message" or "conversation"))
                {
                    bool comments = ServerHost == "carbonio.cr-reunion.fr" &&
                        (atRoot || Value(parent,"id") == "2") &&
                        id is not ("2" or "3" or "4" or "5" or "6") && id.All(char.IsAsciiDigit) &&
                        name.Equals("Comments",StringComparison.OrdinalIgnoreCase);
                    if (comments)
                    {
                        aliases[id] = long.TryParse(Value(folder,"u"), out var unread) ? unread : 0;
                        nextParent = "2";
                    }
                    else
                    {
                        folders.Add(new MailFolder(id,name,visibleParent,Value(folder,"u")));
                        nextParent = id;
                    }
                }
                Visit(folder,nextParent,false);
            }
        }
        foreach (var root in Items(result,"folder")) Visit(root,null,true);
        const string inbox = "inid:\"2\"";
        inboxQuery = aliases.Count == 0 ? inbox : "(" + inbox + " OR " +
            string.Join(" OR ",aliases.Keys.Select(id => "inid:\"" + id + "\"")) + ")";
        if (aliases.Count > 0)
        {
            int index = folders.FindIndex(f => f.Id == "2");
            var entry = index < 0 ? new MailFolder("2","Inbox",null,null) : folders[index];
            long total = (long.TryParse(entry.Unread,out var unread) ? unread : 0) + aliases.Values.Sum();
            entry = entry with { Unread = total.ToString() };
            if (index < 0) folders.Add(entry); else folders[index] = entry;
        }
        return folders;
    }

    public async Task<MailDetail> OpenMail(string id, CancellationToken token)
    {
        var result = await Soap("GetMsg", new
        {
            _jsns = "urn:zimbraMail", m = new { id, html = 1, read = 0, max = 393216, header = SpamHeaders }
        }, token);
        var message = Items(result, "m").FirstOrDefault();
        if (message.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Le serveur n’a pas renvoyé ce message.");

        var sender = GetAddress(message, "f");
        var reply = GetAddress(message, "r");
        string subject = Text(message, "su") ?? "(Sans objet)";
        var parts = BodyParts(message).ToArray();
        string? Content(string media) => parts.Where(part => MediaType(part) == media)
            .Select(part => Text(part, "content")).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        var images = new List<InlineImage>();
        foreach (var part in parts)
        {
            string? number = Value(part, "part"), cid = Text(part, "ci")?.Trim().Trim('<', '>');
            string media = MediaType(part);
            string? location = Text(part, "cl");
            if (!IsRasterPart(media) || number is null || number.Length > 64 ||
                !System.Text.RegularExpressions.Regex.IsMatch(number, @"^[0-9]+(?:\.[0-9]+)*$"))
                continue;
            images.Add(new InlineImage(cid is { Length: <= 512 } ? cid : null, number,
                location is { Length: <= 8192 } ? location : null,
                string.IsNullOrEmpty(cid) && media.StartsWith("image/", StringComparison.Ordinal) &&
                Text(part, "cd") == "inline" && part.TryGetProperty("body", out var bodyFlag) &&
                bodyFlag.ToString() is ("1" or "True" or "true")));
        }
        var html = Content("text/html");
        bool partial = parts.Any(p => MediaType(p) == (html is null ? "text/plain" : "text/html") &&
            p.TryGetProperty("truncated", out var flag) && flag.ToString() is "1" or "True" or "true");
        var recipients = Items(message, "e").Where(item => Text(item, "t") is "t" or "c" or "b")
            .Select(item => new Recipient(Text(item,"t")!, Text(item,"p") ?? Text(item,"d") ?? "", Text(item,"a") ?? ""))
            .ToArray();
        var attachments = new List<DraftPart>();
        bool editable = (sender.Email.Length == 0 || string.Equals(sender.Email, account, StringComparison.OrdinalIgnoreCase))
            && !Items(message, "e").Any(e => Text(e,"t") is not ("f" or "t" or "c" or "b"))
            && !Items(message, "inv").Any();
        void Inspect(JsonElement node)
        {
            foreach (var part in Items(node, "mp"))
            {
                string media = MediaType(part);
                if (Text(part, "cd") == "attachment" || Text(part, "filename") is { Length: > 0 })
                {
                    if (Value(part, "part") is { } number)
                        attachments.Add(new DraftPart(number, Text(part, "filename") ?? "Pièce jointe"));
                    else editable = false;
                    if (Text(part, "ci") is not null) editable = false;
                }
                else if (media is "multipart/mixed" or "multipart/alternative" or "multipart/related") Inspect(part);
                else if (media is not ("text/html" or "text/plain")) editable = false;
            }
        }
        Inspect(message);
        return new MailDetail(id, subject, sender.Name, sender.Email,
            reply.Email.Length > 0 ? reply.Email : sender.Email,
            Content("text/plain") ?? Text(message, "fr") ?? "", html, Date(message),
            (Text(message, "f") ?? "").Contains('u'), recipients, images, partial, attachments, editable && !partial && Value(message,"l") == "6" && Text(message,"rt") is (null or "r") && Value(message,"autoSendTime") is null, Value(message,"origid"), Text(message,"su") ?? "", Value(message,"l"), HasSpamWarning(message));
    }

    private static string MediaType(JsonElement part) =>
        (Text(part, "ct") ?? "").Split(';', 2)[0].Trim().ToLowerInvariant();

    private static IEnumerable<JsonElement> BodyParts(JsonElement item)
    {
        foreach (var child in Items(item, "mp"))
        {
            var media = MediaType(child);
            if (media == "message/rfc822" || string.Equals(Text(child, "cd"), "attachment", StringComparison.OrdinalIgnoreCase)
                && !IsRasterPart(media))
                continue;
            yield return child;
            if (media.StartsWith("multipart/", StringComparison.Ordinal) || media.Length == 0)
                foreach (var part in BodyParts(child)) yield return part;
        }
    }

    private static bool IsRasterPart(string media) => media is "image/png" or "image/x-png" or "image/jpeg"
        or "image/jpg" or "image/pjpeg" or "image/gif" or "image/webp" or "image/bmp" or "image/x-ms-bmp"
        or "image/avif" or "application/octet-stream";

    public Task<(byte[] Bytes, string Type)?> ReadInlineImage(string id, InlineImage part, CancellationToken token)
    {
        var url = new Uri(server, "/service/home/~/?auth=co&id=" + Uri.EscapeDataString(id) + "&part=" + Uri.EscapeDataString(part.Part));
        return ReadMailboxImage(url, token);
    }

    public Task<(byte[] Bytes, string Type)?> ReadSignatureImage(string source, CancellationToken token) =>
        ReadMailboxImage(Uri.TryCreate(source, UriKind.Absolute, out var url) ? url : null, token);

    private bool IsMailboxImageUrl(Uri url) => url.Scheme == Uri.UriSchemeHttps && url.UserInfo.Length == 0 &&
        url.IdnHost == server.IdnHost && url.Port == server.Port &&
        (url.AbsolutePath.StartsWith("/service/home/", StringComparison.Ordinal) || url.AbsolutePath.StartsWith("/home/", StringComparison.Ordinal) ||
         url.AbsolutePath.StartsWith("/static/custom/", StringComparison.Ordinal) || url.AbsolutePath.StartsWith("/service/preview/image/", StringComparison.Ordinal));

    private async Task<(byte[] Bytes, string Type)?> ReadMailboxImage(Uri? url, CancellationToken token)
    {
        const int maxBytes = 12 * 1024 * 1024;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(http.Timeout);
        for (int attempt = 0; account != null && url != null && IsMailboxImageUrl(url) && attempt < 4; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("image/*");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                if (response.Headers.Location is not { } target || !Uri.TryCreate(url, target, out url)) return null;
                continue;
            }
            string? declared = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > maxBytes ||
                (declared != null && !IsRasterPart(declared))) return null;
            await response.Content.LoadIntoBufferAsync(maxBytes, timeout.Token);
            var bytes = await response.Content.ReadAsByteArrayAsync(timeout.Token);
            return RasterType(bytes) is { } type ? (bytes, type) : null;
        }
        return null;
    }

    private static string? RasterType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a])) return "image/png";
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xff, 0xd8, 0xff])) return "image/jpeg";
        if (bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8)) return "image/gif";
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8)) return "image/webp";
        if (bytes.Length >= 14 && bytes.StartsWith("BM"u8)) return "image/bmp";
        if (bytes.Length >= 16 && (bytes[4..].StartsWith("ftypavif"u8) || bytes[4..].StartsWith("ftypavis"u8))) return "image/avif";
        return null;
    }

    public async Task ChangeMail(string id, string operation, string? folder, CancellationToken token)
    {
        var action = new Dictionary<string, string> { ["id"] = id, ["op"] = operation };
        if (folder is not null)
            action["l"] = folder;

        await Soap("MsgAction", new { _jsns = "urn:zimbraMail", action }, token);
    }

    private async Task<JsonElement> Soap<T>(string operation, T body, CancellationToken token)
    {
        if (account is null)
            throw new InvalidOperationException("La session mobile n’est pas confirmée.");
        var request = new
        {
            Header = new { context = new { _jsns = "urn:zimbra", account = new { by = "name", _content = account } } },
            Body = new Dictionary<string, T> { [operation + "Request"] = body }
        };
        using var reply = await PostJson(new Uri(server, "/service/soap/" + operation + "Request"), request, token);
        if (reply.StatusCode == HttpStatusCode.InternalServerError || reply.IsSuccessStatusCode)
        {
            using var faultJson = await ReadJson(reply, token);
            if (faultJson.RootElement.TryGetProperty("Body", out var envelope) &&
                envelope.TryGetProperty("Fault", out var fault) && fault.TryGetProperty("Detail", out var detail) &&
                detail.TryGetProperty("Error", out var error) && Text(error,"Code") is ("service.AUTH_REQUIRED" or "service.AUTH_EXPIRED"))
                throw new MailServerException(HttpStatusCode.Unauthorized,"La session a expiré. Réessaie pour te reconnecter.");
            if (reply.IsSuccessStatusCode && envelope.ValueKind == JsonValueKind.Object &&
                envelope.TryGetProperty(operation + "Response", out var success)) return success.Clone();
        }
        EnsureSuccess(reply, "Carbonio a refusé la demande");
        throw new InvalidOperationException("Carbonio n’a pas confirmé cette opération.");
    }

    private static IEnumerable<JsonElement> Items(JsonElement element, string property)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(property, out var value))
            yield break;
        if (value.ValueKind == JsonValueKind.Object)
            yield return value;
        if (value.ValueKind == JsonValueKind.Array)
            foreach (var item in value.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object)
                    yield return item;
    }

    private static (string Name, string Email) GetAddress(JsonElement message, string type)
    {
        foreach (var item in Items(message, "e"))
            if (Text(item, "t") == type)
            {
                string address = Text(item, "a") ?? "";
                return (Text(item, "p") ?? Text(item, "d") ?? address, address);
            }
        return ("", "");
    }

    private static DateTimeOffset? Date(JsonElement message)
    {
        return long.TryParse(Value(message, "d"), out long timestamp) && timestamp is >= 0 and <= 253402300799999
            ? DateTimeOffset.FromUnixTimeMilliseconds(timestamp)
            : null;
    }

    private static string? Value(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var value))
            return null;
        return value.ValueKind == JsonValueKind.Number ? value.GetRawText() :
            value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private Uri AuthUri(string action) => new(server, $"/zx/auth/v{apiVersion}/{action}");

    private async Task<HttpResponseMessage> PostJson<T>(Uri url, T payload, CancellationToken token)
    {
        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        return await http.PostAsync(url, content, token);
    }

    private static List<OtpMethod> ReadOtpMethods(JsonElement response)
    {
        var methods = new List<OtpMethod>();
        if (response.TryGetProperty("otp", out var otp) && otp.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in otp.EnumerateArray())
            {
                var id = Text(item, "id");
                if (!string.IsNullOrWhiteSpace(id))
                    methods.Add(new OtpMethod(id, Text(item, "label") ?? "Authentificateur"));
            }
        }
        return methods;
    }

    private static string? Text(JsonElement element, string property)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(property, out var value))
            return null;
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0) value = value[0];
        if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("_content", out var content)) value = content;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private static async Task<JsonDocument> ReadJson(HttpResponseMessage reply, CancellationToken token)
    {
        using var stream = await reply.Content.ReadAsStreamAsync(token);
        var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        if (document.RootElement.ValueKind == JsonValueKind.Object)
            return document;
        document.Dispose();
        throw new JsonException();
    }

    private static void EnsureSuccess(HttpResponseMessage response, string message)
    {
        if (!response.IsSuccessStatusCode)
            throw new MailServerException(response.StatusCode, $"{message} (HTTP {(int)response.StatusCode}).");
    }

    public void Dispose() => http.Dispose();
}

internal sealed record OtpMethod(string Id, string Label);
internal sealed record InboxMessage(string Id, string Sender, string Address, string Subject, string Preview, bool Unread, DateTimeOffset? Date, string? FolderId, bool SpamWarning);
internal sealed record JunkSender(string Name, string Address);
internal sealed record MailPage(IReadOnlyList<InboxMessage> Messages, int Offset, bool More, List<JunkSender> JunkSenders, bool LookupFailed);
internal sealed record MailFolder(string Id, string Name, string? ParentId, string? Unread);
internal sealed record MailDetail(string Id, string Subject, string Sender, string Address, string ReplyTo,
    string Content, string? Html, DateTimeOffset? Date, bool Unread, Recipient[] Recipients, List<InlineImage> Images, bool Truncated, List<DraftPart> Attachments, bool EditableDraft, string? OriginalId, string DraftSubject, string? FolderId, bool SpamWarning);
internal sealed record DraftPart(string Part, string Name);
internal sealed record Recipient(string Kind, string Name, string Address);
internal sealed record InlineImage(string? Cid, string Part, string? Location, bool Standalone);
internal sealed class MailServerException(HttpStatusCode status, string message) : InvalidOperationException(message)
{
    public HttpStatusCode Status { get; } = status;
}
