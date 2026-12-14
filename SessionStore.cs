using System.Security.Cryptography;
using System.Text.Json;

namespace CarbonioDesktop;

internal static class SessionStore
{
    public static string DirectoryPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CarbonioDesktop");
    private static string FilePath => Path.Combine(DirectoryPath, "mobile-session.dat");

    public static SavedSession? Load()
    {
        if (!File.Exists(FilePath))
            return null;

        var protectedBytes = File.ReadAllBytes(FilePath);
        byte[] plain = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
        try
        {
            return JsonSerializer.Deserialize<SavedSession>(plain) ??
                throw new InvalidDataException("Session locale invalide.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public static void Save(SavedSession session)
    {
        Directory.CreateDirectory(DirectoryPath);
        string temporary = Path.Combine(DirectoryPath, Guid.NewGuid().ToString("N") + ".tmp");
        byte[] plain = JsonSerializer.SerializeToUtf8Bytes(session);
        try
        {
            File.WriteAllBytes(temporary, ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser));
            File.Move(temporary, FilePath, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            File.Delete(temporary);
        }
    }

    public static void Clear() => File.Delete(FilePath);
}

internal sealed record SavedSession(Uri Server, int Version, string Device, SavedCookie[] Cookies,
    string? Username = null, string? MobileKey = null, string? Account = null);
internal sealed record SavedCookie(string Name, string Value, string Path, string Domain, DateTime Expires);
