using System.Net;
using System.Net.Http;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace CarbonioDesktop;

internal sealed partial class DesktopWindow : Form
{
    private const string MailPageUrl = "https://carbonio-desktop.invalid/mail";
    private static readonly Dictionary<string, (string Name, string Type)> EmbeddedAssets = new()
    {
        ["https://carbonio-desktop.invalid/ai/ort.wasm.min.mjs"] = ("CarbonioDesktop.AI.ort.wasm.min.mjs", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/ort-wasm-simd-threaded.mjs"] = ("CarbonioDesktop.AI.ort-wasm-simd-threaded.mjs", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/ort-wasm-simd-threaded.wasm"] = ("CarbonioDesktop.AI.ort-wasm-simd-threaded.wasm", "application/wasm"),
        ["https://carbonio-desktop.invalid/ai/tokenizers.min.mjs"] = ("CarbonioDesktop.AI.tokenizers.min.mjs", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/franz.js"] = ("CarbonioDesktop.AI.franz.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/mail-types.fr.json"] = ("CarbonioDesktop.AI.mail-types.fr.json", "application/json"),
        ["https://carbonio-desktop.invalid/ai/writing-examples.js"] = ("CarbonioDesktop.AI.writing-examples.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/workday.js"] = ("CarbonioDesktop.AI.workday.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/planner.js"] = ("CarbonioDesktop.AI.planner.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/priority.js"] = ("CarbonioDesktop.AI.priority.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/runtime.js"] = ("CarbonioDesktop.AI.runtime.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/ai/wllama.wasm"] = ("CarbonioDesktop.AI.wllama.wasm", "application/wasm"),
        ["https://carbonio-desktop.invalid/ai/default.gguf"] = ("CarbonioDesktop.AI.default.gguf", "application/octet-stream"),
        ["https://carbonio-desktop.invalid/panes.js"] = ("CarbonioDesktop.PaneLayout.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/mail-templates.js"] = ("CarbonioDesktop.MailTemplates.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/composer.js"] = ("CarbonioDesktop.Composer.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/reader.js"] = ("CarbonioDesktop.MessageRenderer.js", "text/javascript"),
        ["https://carbonio-desktop.invalid/theme/assistant.gif"] = ("CarbonioDesktop.Theme.assistant.gif", "image/gif"),
        ["https://carbonio-desktop.invalid/theme/assistant.png"] = ("CarbonioDesktop.Theme.assistant.png", "image/png"),
        ["https://carbonio-desktop.invalid/theme/mark.png"] = ("CarbonioDesktop.Theme.CarbonioMark.png", "image/png"),
        ["https://carbonio-desktop.invalid/region-logo.png"] = ("CarbonioDesktop.RegionLogo.png", "image/png"),
        ["https://carbonio-desktop.invalid/theme/mail.css"] = ("CarbonioDesktop.Theme.mail.css", "text/css; charset=utf-8"),
        ["https://carbonio-desktop.invalid/theme/oxide.css"] = ("CarbonioDesktop.Theme.oxide.css", "text/css; charset=utf-8"),
        ["https://carbonio-desktop.invalid/theme/mail_trait24v3.png"] = ("CarbonioDesktop.Theme.mail_trait24v3.png", "image/png"),
        ["https://carbonio-desktop.invalid/theme/mail_logo24v3.jpg"] = ("CarbonioDesktop.Theme.mail_logo24v3.jpg", "image/jpeg"),
    };
    private static readonly JsonSerializerOptions MessageJson = new(JsonSerializerDefaults.Web);
    private readonly CancellationTokenSource lifetime = new();
    private readonly TableLayoutPanel startup = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private readonly Label startupStatus = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomCenter };
    private readonly Button retry = new() { Text = "Réessayer", AutoSize = true, Anchor = AnchorStyles.Top, Visible = false };
    private WebView2? browser;
    private TaskCompletionSource? interfaceReady;
    private MailDetail? openMessage;
    private MobileSession? session;
    private string? accountName;
    private readonly SemaphoreSlim verification = new(1,1);
    private DateTime verifyAfter;
    private bool loading;
    private bool ready;
    private bool busy;

    private NotifyIcon? reminderNotification;
    private readonly System.Windows.Forms.Timer reminderTimer = new() { Interval = 15000 };
    private readonly Icon? defaultIcon;
    private readonly Icon? regionIcon;

    static DesktopWindow()
    {
        const string prefix = "CarbonioDesktop.Theme.";
        foreach (var resource in typeof(DesktopWindow).Assembly.GetManifestResourceNames())
            if (resource.StartsWith(prefix, StringComparison.Ordinal) && resource.EndsWith(".woff2", StringComparison.Ordinal))
                EmbeddedAssets.Add("https://carbonio-desktop.invalid/theme/" + resource[prefix.Length..], (resource, "font/woff2"));
    }

    public DesktopWindow()
    {
        Text = "Carbonio Desktop";
        defaultIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        using var regionalResource = typeof(DesktopWindow).Assembly.GetManifestResourceStream("CarbonioDesktop.Theme.Region.ico");
        if (regionalResource is not null)
        {
            using var regionalIcon = new Icon(regionalResource);
            regionIcon = (Icon)regionalIcon.Clone();
        }
        Icon = defaultIcon;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1250, 770);
        MinimumSize = new Size(720, 470);
        startup.ColumnCount = 1;
        startup.RowCount = 3;
        startup.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        startup.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        startup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        startup.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        startupStatus.Text = "Chargement de la messagerie…";
        startup.Controls.Add(startupStatus, 0, 0);
        startup.Controls.Add(retry, 0, 1);
        Controls.Add(startup);
        retry.Click += async (_, _) => await LoadInterface();
        Shown += async (_, _) => await LoadInterface();
        reminderTimer.Tick += (_, _) => { if (ready && session != null) Post("reminderTick"); };
        reminderTimer.Start();
        FormClosed += (_, _) =>
        {
            reminderTimer.Dispose();
            reminderNotification?.Dispose();
            lifetime.Cancel();
            session?.Dispose();
            lifetime.Dispose();
            Icon = null;
            defaultIcon?.Dispose();
            regionIcon?.Dispose();
        };
    }

    private async Task LoadInterface()
    {
        if (loading || IsDisposed)
            return;

        loading = true;
        ready = false;
        retry.Visible = false;
        startupStatus.Text = "Chargement de la messagerie…";
        startup.Visible = true;
        browser?.Dispose();
        var view = new WebView2 { Dock = DockStyle.Fill };
        browser = view;
        Controls.Add(view);
        startup.BringToFront();

        var handshake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        interfaceReady = handshake;
        var token = lifetime.Token;
        try
        {
            using var stream = typeof(DesktopWindow).Assembly.GetManifestResourceStream("CarbonioDesktop.Mail.html")
                ?? throw new InvalidOperationException("Interface embarquée introuvable.");
            using var reader = new StreamReader(stream);
            string page = await reader.ReadToEndAsync(token);
            string version = Application.ProductVersion.Split('+')[0];
            byte[] html = System.Text.Encoding.UTF8.GetBytes(page.Replace("{{APP_VERSION}}", version, StringComparison.Ordinal));

            var environment = await CoreWebView2Environment.CreateAsync(
                    userDataFolder: Path.Combine(SessionStore.DirectoryPath, "InterfaceWeb"))
                .WaitAsync(TimeSpan.FromSeconds(20), token);
            await view.EnsureCoreWebView2Async(environment).WaitAsync(TimeSpan.FromSeconds(20), token);
            if (IsDisposed)
                return;

            var web = view.CoreWebView2 ?? throw new InvalidOperationException("WebView2 n’a pas été initialisé.");
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.AreDefaultContextMenusEnabled = true;
            web.Settings.IsWebMessageEnabled = true;
            web.NewWindowRequested += (_, args) => args.Handled = true;
            web.FrameNavigationStarting += (_, args) => args.Cancel = true;
            web.AddWebResourceRequestedFilter("https://carbonio-desktop.invalid/*",
                CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            web.WebResourceRequested += async (_, args) =>
            {
                if (args.Request.Method == "GET" && Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var uri) &&
                    EmbeddedAssets.TryGetValue(uri.AbsoluteUri, out var asset) &&
                    typeof(DesktopWindow).Assembly.GetManifestResourceStream(asset.Name) is { } stream)
                {
                    args.Response = environment.CreateWebResourceResponse(stream, 200, "OK",
                        $"Content-Type: {asset.Type}\r\nCache-Control: no-store");
                    return;
                }
                const string signaturePrefix = "https://carbonio-desktop.invalid/signature-image?url=";
                if (args.Request.Method == "GET" && args.ResourceContext == CoreWebView2WebResourceContext.Image &&
                    session is { } signatureSession && args.Request.Uri.StartsWith(signaturePrefix, StringComparison.Ordinal))
                {
                    using var deferral = args.GetDeferral();
                    (byte[] Bytes, string Type)? image = null;
                    try
                    {
                        string source = Uri.UnescapeDataString(args.Request.Uri[signaturePrefix.Length..]);
                        image = await signatureSession.ReadSignatureImage(source, token);
                    }
                    catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or ObjectDisposedException) { }
                    if (!IsDisposed && ReferenceEquals(browser, view))
                        args.Response = image is { } found && ReferenceEquals(session, signatureSession)
                            ? environment.CreateWebResourceResponse(new MemoryStream(found.Bytes, false), 200, "OK",
                                $"Content-Type: {found.Type}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff")
                            : environment.CreateWebResourceResponse(Stream.Null, 404, "Not Found", "");
                    return;
                }
                if (args.Request.Method == "GET" && args.ResourceContext == CoreWebView2WebResourceContext.Image &&
                    session is { } active && openMessage is { } mail &&
                    args.Request.Uri.StartsWith("https://carbonio-desktop.invalid/inline/", StringComparison.Ordinal))
                {
                    string prefix = "https://carbonio-desktop.invalid/inline/" + Uri.EscapeDataString(mail.Id) + "/";
                    var part = mail.Images.Find(p => args.Request.Uri == prefix + p.Part);
                    if (part is not null)
                    {
                        using var deferral = args.GetDeferral();
                        (byte[] Bytes, string Type)? image = null;
                        try { image = await active.ReadInlineImage(mail.Id, part, token); }
                        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or ObjectDisposedException or IOException) { }
                        if (!IsDisposed && ReferenceEquals(browser, view))
                            args.Response = image is { } found && ReferenceEquals(active, session) && ReferenceEquals(mail, openMessage)
                                ? environment.CreateWebResourceResponse(new MemoryStream(found.Bytes, false), 200, "OK",
                                    $"Content-Type: {found.Type}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff")
                                : environment.CreateWebResourceResponse(Stream.Null, 404, "Not Found", "");
                        return;
                    }
                }
                args.Response = args.Request.Uri == MailPageUrl && args.Request.Method == "GET"
                    ? environment.CreateWebResourceResponse(new MemoryStream(html, writable: false), 200, "OK",
                        "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store")
                    : environment.CreateWebResourceResponse(Stream.Null, 404, "Not Found", "");
            };
            ulong? mailNavigation = null;
            web.NavigationStarting += (_, args) =>
            {
                args.Cancel = ready || args.Uri != MailPageUrl;
                if (!args.Cancel)
                    mailNavigation = args.NavigationId;
            };
            web.NavigationCompleted += (_, args) =>
            {
                if (mailNavigation == args.NavigationId && !args.IsSuccess)
                    handshake.TrySetException(new InvalidOperationException($"Navigation WebView2 interrompue ({args.WebErrorStatus})."));
            };
            web.WebMessageReceived += (_, args) =>
            {
                if (args.Source != MailPageUrl || IsDisposed)
                    return;
                string json = args.WebMessageAsJson;
                BeginInvoke(async () =>
                {
                    if (ReferenceEquals(browser, view) && !retry.Visible)
                        {
                            using var packet = JsonDocument.Parse(json);
                            if (packet.RootElement.TryGetProperty("rpc", out var request))
                                await ComposeRequest(packet.RootElement, request.GetInt32(), view);
                            else
                                await HandleAction(json);
                        }
                });
            };
            web.ProcessFailed += (_, args) =>
            {
                if (!ReferenceEquals(browser, view) || IsDisposed ||
                    args.ProcessFailedKind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or
                        CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive))
                    return;
                var failure = new InvalidOperationException($"Processus WebView2 interrompu ({args.ProcessFailedKind}).");
                if (!handshake.TrySetException(failure))
                    ShowStartupError(failure.Message);
            };

            web.Navigate(MailPageUrl);
            await handshake.Task.WaitAsync(TimeSpan.FromSeconds(15), token);
            if (!IsDisposed && !retry.Visible)
                startup.Visible = false;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or IOException or
                                   InvalidOperationException or UnauthorizedAccessException or TimeoutException or
                                   System.Runtime.InteropServices.COMException)
        {
            if (!IsDisposed)
                ShowStartupError(ex switch
                {
                    WebView2RuntimeNotFoundException =>
                        "Installe ou répare Microsoft Edge WebView2 Runtime, puis clique sur Réessayer.",
                    TimeoutException =>
                        "WebView2 n’a pas confirmé le chargement à temps.",
                    InvalidOperationException => ex.Message,
                    _ => $"Erreur WebView2 (0x{ex.HResult:X8})."
                });
        }
        finally
        {
            loading = false;
        }
    }

    private void ShowStartupError(string detail)
    {
        if (browser is not null)
            browser.Visible = false;
        startupStatus.Text = $"La messagerie n’a pas pu s’afficher.\n\n{detail}";
        retry.Enabled = !busy;
        retry.Visible = true;
        startup.Visible = true;
        startup.BringToFront();
    }

    private async Task HandleAction(string json)
    {
        if (busy || IsDisposed)
            return;
        busy = true;
        try
        {
            using var message = JsonDocument.Parse(json);
            var input = message.RootElement;
            string action = Required(input, "action", 40);
            var token = lifetime.Token;
            if (session is { } active && action is not ("logout" or "ready" or "login" or "resume"))
                await CheckActiveSession(active, token);
            switch (action)
            {
                case "ready" when !ready:
                    ready = true;
                    interfaceReady?.TrySetResult();
                    if (session is not null && accountName is not null)
                        Post("signedIn", new { account = accountName, host = session.ServerHost });
                    else { ShowProfiles(); await ResumeSession(token); }
                    break;
                case "resume" when session is null:
                    await ResumeSession(token,input.TryGetProperty("direct",out var mode) ? mode.GetBoolean() : null);
                    break;
                case "login":
                    if (session is null)
                        await Login(token,input.GetProperty("direct").GetBoolean());
                    break;
                case "logout":
                    writingInference?.Cancel();
                    writingDownload?.Cancel();
                    chosenFiles.Clear();
                    if (session?.Snapshot() is { Username: { } user, MobileKey: { } key } last)
                        SessionStore.Remember(new CarbonioQrCredentials(last.Server,user,key));
                    SessionStore.Clear();
                    TraceConnection("Session fermée.");
                    ShowProfiles();
                    openMessage = null;
                    session?.Dispose();
                    session = null;
                    Icon = defaultIcon;
                    accountName = null;
                    Post("signedOut", new { status = "" });
                    break;
                case "profileLogin" when session is null:
                    var profile = SessionStore.GetProfile(Required(input,"profile",32));
                    await ConnectCredential(new CarbonioQrCredentials(profile.Server,profile.Username,profile.Key),input.GetProperty("direct").GetBoolean(),token);
                    break;
                case "forgetProfile" when session is null:
                    var forgotten = SessionStore.GetProfile(Required(input,"profile",32));
                    var saved = SessionStore.Load();
                    if (saved?.Server == forgotten.Server && saved.Username == forgotten.Username && saved.MobileKey == forgotten.Key) SessionStore.Clear();
                    SessionStore.Forget(forgotten.Id);
                    ShowProfiles();
                    break;
                case "diagnose" when session is null:
                    var host = Optional(input,"host",300);
                    var server = string.IsNullOrWhiteSpace(host) ? diagnosticServer : DiagnosticOrigin(host);
                    if (server == null) throw new FormatException("Indique un serveur ou importe un QR pour commencer.");
                    Target(server);
                    await ConnectionDiagnostics.Run(server,input.GetProperty("direct").GetBoolean(),TraceConnection,token);
                    break;
                case "dnsAdapters" when session is null:
                    Post("dnsAdapters",AdapterDns.List());
                    break;
                case "dnsApply" or "dnsRestore" when session is null:
                    try { TraceConnection(await AdapterDns.Change(Guid.Parse(Required(input,"adapter",40)),action=="dnsRestore",this)); }
                    finally { Post("dnsAdapters",AdapterDns.List()); }
                    break;
                case "webChats":
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        new UriBuilder("https://" + Session().ServerHost) { Path = "/carbonio/chats" }.Uri.AbsoluteUri) { UseShellExecute = true });
                    break;
                case "folders":
                    Post("folders", await Session().ReadFolders(token));
                    break;
                case "list":
                    int offset = input.TryGetProperty("offset", out var page) && page.TryGetInt32(out int parsed)
                        ? Math.Clamp(parsed, 0, 100000) : 0;
                    Post("list", await Session().ReadMail(Id(input, "folder"), Optional(input, "filter", 300) ?? "", offset, token,
                        Optional(input, "sortBy", 16) ?? "dateDesc", Optional(input, "criteria", 64) ?? ""));
                    break;
                case "open":
                    openMessage = await Session().OpenMail(Id(input, "id"), token);
                    Post("message", openMessage);
                    break;
                case "openLink":
                    if (openMessage is not null && Uri.TryCreate(Required(input, "url", 8192), UriKind.Absolute, out var link) &&
                        link.Scheme is "http" or "https" && link.UserInfo.Length == 0 && link.Host.Length > 0)
                    {
                        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true }); }
                        catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException("Windows n’a pas pu ouvrir ce lien dans le navigateur."); }
                    }
                    break;
                case "move":
                    await Session().ChangeMail(Id(input, "id"), "move", Id(input, "folder"), token);
                    Post("changed", "Message déplacé.");
                    break;
                case "trash":
                    await Session().ChangeMail(Id(input, "id"), "trash", null, token);
                    Post("changed", "Message déplacé dans la corbeille.");
                    break;
                case "read":
                case "unread":
                    await Session().ChangeMail(Id(input, "id"), action == "read" ? "read" : "!read", null, token);
                    Post("changed", action == "read" ? "Message marqué comme lu." : "Message marqué comme non lu.");
                    break;
                case "saveDraft":
                case "send":
                    await Submit(input, action == "saveDraft", token);
                    chosenFiles.Clear();
                    Post(action == "saveDraft" ? "draftSaved" : "sent", action == "saveDraft" ? "Brouillon enregistré sur Carbonio." : "Message envoyé.");
                    break;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or
                                   OperationCanceledException or IOException or UnauthorizedAccessException or
                                   CryptographicException or FormatException or ArgumentException or System.ComponentModel.Win32Exception or System.Net.NetworkInformation.NetworkInformationException)
        {
            if (ex is MailServerException { Status: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden }) verifyAfter = DateTime.MinValue;
            if (!IsDisposed)
                Post("error", ex is InvalidOperationException or FormatException ? ex.Message :
                    "Impossible de terminer l’opération. Vérifie ta connexion et réessaie.");
        }
        finally
        {
            busy = false;
            if (!IsDisposed && retry.Visible)
                retry.Enabled = true;
            Post("done");
        }
    }

    private readonly Queue<string> connectionJournal = new();
    private Uri? diagnosticServer;

private void TraceConnection(string message)
	{
		connectionJournal.Enqueue($"{DateTime.Now:HH:mm:ss}  {message}");
		while (connectionJournal.Count > 160)
		{
			connectionJournal.Dequeue();
		}
		Post("connectionLog", connectionJournal.ToArray());
	}

	private void ShowProfiles()
	{
		Post("connectionProfiles", (from p in SessionStore.Profiles()
			select new
			{
				Id = p.Id,
				host = p.Server.Authority,
				label = $"{p.Username} · {p.Server.Authority} · {p.Updated.ToLocalTime():dd/MM/yyyy HH:mm}"
			}).ToArray());
	}

	private static Uri DiagnosticOrigin(string value)
	{
		if (!value.Contains("://"))
		{
			value = "https://" + value;
		}
		if (!Uri.TryCreate(value, UriKind.Absolute, out var result) || result.Scheme != "https" || result.UserInfo.Length != 0 || result.AbsolutePath != "/" || result.Query.Length != 0 || result.Fragment.Length != 0)
		{
			throw new FormatException("Indique uniquement le nom HTTPS du serveur Carbonio.");
		}
		return result;
	}

	private void Target(Uri server)
	{
		diagnosticServer = server;
		Post("connectionHost", server.Authority);
	}

	private async Task ResumeSession(CancellationToken token, bool? direct = null)
    {
        SavedSession? saved;
        try
        {
            saved = SessionStore.Load();
        }
        catch (Exception ex) when (ex is CryptographicException or InvalidDataException or JsonException)
        {
            Post("signedOut", new { status = "La session enregistrée ne peut pas être lue. Importe à nouveau ton QR." });
            return;
        }

        if (saved is null)
        {
            Post("signedOut", new { status = "" });
            return;
        }

        Target(saved.Server);
        if (saved.Username != null && saved.MobileKey != null) {
            SessionStore.Remember(new CarbonioQrCredentials(saved.Server,saved.Username,saved.MobileKey));
            ShowProfiles();
        }
        if (direct.HasValue) saved = saved with { Direct = direct.Value };
        TraceConnection("Reprise de session · " + (saved.Direct ? "direct" : "proxy système"));
        var candidate = MobileSession.Resume(saved);
        try
        {
            string account = await candidate.RestoreAccount(saved.Account, (methods, ct) => ValidateOtp(candidate,methods,ct), token);
            Activate(candidate, account);
        }
        catch (MailServerException ex) when (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            TraceConnection(ConnectionDiagnostics.Explain(ex));
            Post("signedOut", new { status = "Carbonio a refusé la reconnexion. Réessaie ou importe un nouveau QR si la clé a été révoquée.", retry = true });
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            TraceConnection(ConnectionDiagnostics.Explain(ex));
            await ConnectionDiagnostics.Run(saved.Server,saved.Direct,TraceConnection,token);
            Post("signedOut", new
            {
                status = ex is InvalidOperationException ? ex.Message : "Impossible de reprendre la session. Réessaie lorsque le serveur est accessible.",
                retry = true
            });
        }
        finally
        {
            if (session != candidate)
                candidate.Dispose();
        }
    }

    private async Task Login(CancellationToken token, bool direct)
    {
        CarbonioQrCredentials? credential;
        using (var dialog = new QrImportDialog())
        {
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;
            credential = dialog.Credentials;
        }
        if (credential is null || MessageBox.Show(this,
                $"Ouvrir une session pour {credential.Username} sur {credential.Server.Authority} et mémoriser sa clé mobile pour ton compte Windows sur ce poste ?",
                "Confirmer le serveur Carbonio", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;

        SessionStore.Remember(credential);
        ShowProfiles();
        await ConnectCredential(credential,direct,token);
    }

    private async Task ConnectCredential(CarbonioQrCredentials credential, bool direct, CancellationToken token)
    {
        Target(credential.Server);
        TraceConnection("Connexion à " + credential.Server.Authority + (direct ? " · direct" : " · proxy système"));
        var candidate = new MobileSession(credential.Server,direct);
        try
        {
            var methods = await candidate.BeginLogin(credential, token);
            TraceConnection(methods == null ? "Authentification mobile acceptée." : "Second facteur demandé.");
            if (methods != null) await ValidateOtp(candidate, methods, token);

            var account = await candidate.VerifyAccount(token);
            Activate(candidate, account);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException)
        {
            TraceConnection(ConnectionDiagnostics.Explain(ex));
            if (ex is not InvalidOperationException)
                await ConnectionDiagnostics.Run(credential.Server, direct, TraceConnection, token);
            throw;
        }
        finally
        {
            if (session != candidate)
                candidate.Dispose();
        }
    }

    private async Task ValidateOtp(MobileSession active, IReadOnlyList<OtpMethod> methods, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var otp = new OtpDialog(methods);
        if (otp.ShowDialog(this) != DialogResult.OK)
            throw new InvalidOperationException("Validation annulée. Tu peux réessayer la connexion.");
        await active.CompleteSecondFactor(otp.Method, otp.Code, token);
    }

    private async Task CheckActiveSession(MobileSession active, CancellationToken token)
    {
        await verification.WaitAsync(token);
        try
        {
            if (active != session) throw new InvalidOperationException("La session a changé.");
            if (DateTime.UtcNow < verifyAfter) return;
            await active.RestoreAccount(accountName, (methods,ct) => ValidateOtp(active,methods,ct), token);
            if (active != session || IsDisposed) throw new OperationCanceledException(token);
            if (active.Snapshot() is { } saved) SessionStore.Save(saved);
            verifyAfter = DateTime.UtcNow.AddMinutes(5);
        }
        finally { verification.Release(); }
    }

    private void Activate(MobileSession connected, string account)
    {
        if (IsDisposed)
        {
            connected.Dispose();
            return;
        }
        session?.Dispose();
        session = connected;
        verifyAfter = DateTime.UtcNow.AddMinutes(5);
        Icon = connected.ServerHost == "carbonio.cr-reunion.fr" ? regionIcon ?? defaultIcon : defaultIcon;
        accountName = account;
        string? note = null;
        try
        {
            if (connected.Snapshot() is { } saved)
                SessionStore.Save(saved);
            else
                note = "Le serveur n’a pas fourni de session réutilisable.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            note = "La session a été ouverte. Windows n’a pas pu l’enregistrer sur ce poste.";
        }
        Post("signedIn", new { account, note, host = connected.ServerHost });
    }

    private MobileSession Session() => session ?? throw new InvalidOperationException("Connecte-toi avec ton QR Carbonio.");

    private void Post(string type, object? data = null)
    {
        if (IsDisposed || retry.Visible)
            return;

        try
        {
            browser?.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new { type, data }, MessageJson));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            ShowStartupError($"La communication avec WebView2 a été interrompue (0x{ex.HResult:X8}).");
        }
    }

    private static string Id(JsonElement input, string name)
    {
        string id = Required(input, name, 128);
        return id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' or ':') ? id :
            throw new FormatException("Impossible d’identifier ce message ou ce dossier.");
    }

    private static string Required(JsonElement input, string name, int maximum)
    {
        return Optional(input, name, maximum) is { Length: > 0 } value ? value :
            throw new FormatException("Un champ obligatoire est vide.");
    }

    private static string? Optional(JsonElement input, string name, int maximum)
    {
        if (!input.TryGetProperty(name, out var item) || item.ValueKind == JsonValueKind.Null)
            return null;
        if (item.ValueKind != JsonValueKind.String)
            throw new FormatException("Le format du champ est invalide.");
        string value = item.GetString() ?? "";
        return value.Length > maximum ? throw new FormatException("Un champ dépasse la taille autorisée.") : value;
    }
}
