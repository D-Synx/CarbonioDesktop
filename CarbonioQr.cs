using System.Text;
using System.Text.Json;

namespace CarbonioDesktop;

internal static class CarbonioQr
{
    public const int MaxTextLength = 16_384;

    public static bool TryGetServer(string text, out Uri? server)
    {
        var credentials = Read(text);
        server = credentials?.Server;
        return server is not null;
    }

    public static CarbonioQrCredentials? Read(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Length > MaxTextLength)
            return null;

        try
        {
            if (!text.StartsWith('{'))
            {
                string base64 = text.Replace('-', '+').Replace('_', '/');
                base64 = base64.PadRight((base64.Length + 3) / 4 * 4, '=');
                text = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            }

            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("auth_method", out var method) ||
                method.ValueKind != JsonValueKind.String || !method.ValueEquals("password") ||
                !root.TryGetProperty("auth_payload", out var payload) ||
                payload.ValueKind != JsonValueKind.Object ||
                !payload.TryGetProperty("user", out var user) || user.ValueKind != JsonValueKind.String ||
                !payload.TryGetProperty("password", out var password) || password.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("auth_endpoint", out var endpoints) ||
                endpoints.ValueKind != JsonValueKind.Array)
                return null;

            var userName = user.GetString();
            var secret = password.GetString();
            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(secret))
                return null;

            Uri? match = null;
            foreach (var endpoint in endpoints.EnumerateArray())
            {
                if (endpoint.ValueKind != JsonValueKind.Object ||
                    !endpoint.TryGetProperty("url", out var url) || url.ValueKind != JsonValueKind.String ||
                    !Uri.TryCreate(url.GetString(), UriKind.Absolute, out var address) ||
                    address.Scheme != Uri.UriSchemeHttps || address.Host.Length == 0 ||
                    address.UserInfo.Length != 0 || address.Query.Length != 0 ||
                    address.Fragment.Length != 0 || address.AbsolutePath.TrimEnd('/') != "/zx/auth")
                    continue;

                var origin = new Uri(address.GetLeftPart(UriPartial.Authority));
                if (match is not null && match != origin)
                    return null;
                match = origin;
            }

            return match is null ? null : new CarbonioQrCredentials(match, userName, secret);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }
}

internal sealed class CarbonioQrCredentials(Uri server, string username, string password)
{
    public Uri Server { get; } = server;
    public string Username { get; } = username;
    public string Password { get; } = password;
}
