using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace CarbonioDesktop;

internal static class SessionStore
{
	internal sealed record Profile(string Id, Uri Server, string Username, string Key, DateTime Updated);

	public static string DirectoryPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CarbonioDesktop");

	private static string FilePath => Path.Combine(DirectoryPath, "mobile-session.dat");

	public static SavedSession? Load()
	{
		if (!File.Exists(FilePath))
		{
			return null;
		}
		return Read<SavedSession>(FilePath);
	}

	private static T Read<T>(string path) where T : class
	{
		byte[] array = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
		try
		{
			return JsonSerializer.Deserialize<T>(array) ?? throw new InvalidDataException("Session locale invalide.");
		}
		finally
		{
			CryptographicOperations.ZeroMemory(array);
		}
	}

	public static void Save(SavedSession session)
	{
		Write(FilePath, session);
	}

	private static void Write<T>(string path, T session)
	{
		Directory.CreateDirectory(DirectoryPath);
		string text = Path.Combine(DirectoryPath, Guid.NewGuid().ToString("N") + ".tmp");
		byte[] array = JsonSerializer.SerializeToUtf8Bytes(session);
		try
		{
			File.WriteAllBytes(text, ProtectedData.Protect(array, null, DataProtectionScope.CurrentUser));
			File.Move(text, path, overwrite: true);
		}
		finally
		{
			CryptographicOperations.ZeroMemory(array);
			File.Delete(text);
		}
	}

	private static string ProfilePath(string id)
	{
		return Path.Combine(DirectoryPath, "profile-" + Guid.ParseExact(id, "N").ToString("N") + ".dat");
	}

	internal static List<Profile> Profiles()
	{
		List<Profile> list = new List<Profile>();
		if (Directory.Exists(DirectoryPath))
		{
			foreach (string item in Directory.EnumerateFiles(DirectoryPath, "profile-*.dat"))
			{
				try
				{
					list.Add(Read<Profile>(item));
				}
				catch (Exception ex) when (ex is CryptographicException or JsonException or InvalidDataException)
				{
				}
			}
		}
		return list.OrderByDescending((Profile p) => p.Updated).ToList();
	}

	internal static Profile GetProfile(string id)
	{
		return Read<Profile>(ProfilePath(id));
	}

	internal static void Forget(string id)
	{
		File.Delete(ProfilePath(id));
	}

	internal static void Remember(CarbonioQrCredentials credential)
	{
		if (!Profiles().Any((Profile p) => p.Server == credential.Server && string.Equals(p.Username, credential.Username, StringComparison.OrdinalIgnoreCase) && p.Key == credential.Password))
		{
			Profile profile = new Profile(Guid.NewGuid().ToString("N"), credential.Server, credential.Username, credential.Password, DateTime.UtcNow);
			Write(ProfilePath(profile.Id), profile);
		}
	}

	public static void Clear()
	{
		File.Delete(FilePath);
	}
}

internal sealed record SavedSession(Uri Server, int Version, string Device, SavedCookie[] Cookies,
    string? Username = null, string? MobileKey = null, string? Account = null, bool Direct = false);
internal sealed record SavedCookie(string Name, string Value, string Path, string Domain, DateTime Expires);
