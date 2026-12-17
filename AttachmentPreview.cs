using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.WinForms;

namespace CarbonioDesktop;

internal sealed partial class MobileSession
{
    internal async Task SavePart(string id, string part, string destination, CancellationToken token)
    {
        if (!Regex.IsMatch(part, @"\A[0-9]+(?:\.[0-9]+)*\z"))
            throw new FormatException("Identifiant de pièce jointe invalide.");
        var uri = new Uri(server, "/service/home/~/?auth=co&id=" + Uri.EscapeDataString(id) + "&part=" + part);
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            await using (var source = await response.Content.ReadAsStreamAsync(token))
            await using (var target = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
                await source.CopyToAsync(target, token);
            File.Move(temporary, destination, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    internal async Task<byte[]> ReadPreview(string id, string part, CancellationToken token)
    {
        if (!Regex.IsMatch(part, @"\A[0-9]+(?:\.[0-9]+)*\z"))
            throw new FormatException("Identifiant de pièce jointe invalide.");
        const int limit = 24 * 1024 * 1024;
        var uri = new Uri(server, "/service/home/~/?auth=co&id=" + Uri.EscapeDataString(id) + "&part=" + part);
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > limit)
            throw new FormatException("L’aperçu est limité à 24 Mio.");
        await response.Content.LoadIntoBufferAsync(limit, token);
        return await response.Content.ReadAsByteArrayAsync(token);
    }
}

internal sealed partial class DesktopWindow
{
    private static async Task<string> AttachmentThumbnail(MobileSession active, string id, string part, CancellationToken token)
    {
        var bytes = await active.ReadPreview(id, part, token);
        if (bytes.Length > 4 * 1024 * 1024) return "";
        string? type = bytes.AsSpan().StartsWith(new byte[] {137,80,78,71,13,10,26,10}) ? "image/png"
            : bytes.AsSpan().StartsWith(new byte[] {255,216,255}) ? "image/jpeg"
            : bytes.AsSpan().StartsWith("GIF87a"u8) || bytes.AsSpan().StartsWith("GIF89a"u8) ? "image/gif"
            : bytes.Length >= 12 && bytes.AsSpan().StartsWith("RIFF"u8) && bytes.AsSpan(8).StartsWith("WEBP"u8) ? "image/webp"
            : null;
        return type is null ? "" : $"data:{type};base64,{Convert.ToBase64String(bytes)}";
    }

    private async Task PreviewAttachment(MobileSession active, WebView2 source, string id, string part,
        string name, CancellationToken token)
    {
        var bytes = await active.ReadPreview(id, part, token);
        string type = bytes.AsSpan().StartsWith("%PDF-"u8) ? "application/pdf"
            : bytes.AsSpan().StartsWith(new byte[] {137,80,78,71,13,10,26,10}) ? "image/png"
            : bytes.AsSpan().StartsWith(new byte[] {255,216,255}) ? "image/jpeg"
            : bytes.AsSpan().StartsWith("GIF87a"u8) || bytes.AsSpan().StartsWith("GIF89a"u8) ? "image/gif"
            : bytes.Length >= 12 && bytes.AsSpan().StartsWith("RIFF"u8) && bytes.AsSpan(8).StartsWith("WEBP"u8) ? "image/webp"
            : throw new FormatException("Ce contenu ne correspond pas à un PDF ou à une image prise en charge.");
        if (!ReferenceEquals(active, session) || source.IsDisposed) return;
        using var viewer = new WebView2 { Dock = DockStyle.Fill };
        using var form = new Form { Text = name, Width = 1040, Height = 760,
            StartPosition = FormStartPosition.CenterParent, KeyPreview = true };
        form.Controls.Add(viewer);
        form.KeyDown += (_, e) => { if (e.KeyCode == System.Windows.Forms.Keys.Escape) form.Close(); };
        form.Shown += async (_, _) =>
        {
            try
            {
                await viewer.EnsureCoreWebView2Async(source.CoreWebView2.Environment);
                if (viewer.IsDisposed || !ReferenceEquals(active, session)) return;
                var web = viewer.CoreWebView2;
                web.Settings.AreHostObjectsAllowed = false;
                web.Settings.IsWebMessageEnabled = false;
                web.Settings.IsScriptEnabled = false;
                web.NewWindowRequested += (_, e) => e.Handled = true;
                string url = "https://preview.invalid/" + Uri.EscapeDataString(Path.GetFileName(name));
                web.NavigationStarting += (_, e) => e.Cancel = e.Uri.Split('#')[0] != url;
                web.AddWebResourceRequestedFilter("*", Microsoft.Web.WebView2.Core.CoreWebView2WebResourceContext.All);
                web.WebResourceRequested += (_, e) =>
                {
                    bool allowed = e.Request.Uri == url && e.Request.Method == "GET";
                    e.Response = allowed
                        ? web.Environment.CreateWebResourceResponse(new MemoryStream(bytes, false), 200, "OK",
                            $"Content-Type: {type}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff")
                        : web.Environment.CreateWebResourceResponse(Stream.Null, 404, "Not Found", "");
                };
                web.Navigate(url);
            }
            catch (Exception) when (viewer.IsDisposed) { }
            catch (Exception ex) { MessageBox.Show(form, ex.Message, "Aperçu indisponible"); form.Close(); }
        };
        form.ShowDialog(this);
    }
}

