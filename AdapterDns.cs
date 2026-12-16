using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CarbonioDesktop;

internal static class AdapterDns
{
	private static readonly string[] Cloudflare = new string[2] { "1.1.1.1", "1.0.0.1" };

	private static string Backup(Guid id)
	{
		return Path.Combine(SessionStore.DirectoryPath, $"dns-ipv4-{id:N}.json");
	}

	private static string[] Manual(Guid id)
	{
		using RegistryKey? registryKey = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces\\" + id.ToString("B"));
		if (registryKey == null)
		{
			throw new InvalidOperationException("Configuration IPv4 de cette carte inaccessible.");
		}
		return Validate(((registryKey.GetValue("NameServer") as string) ?? "").Split(new char[4] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
	}

	private static string[] Validate(string[] addresses)
	{
		if (addresses.Length > 64 || addresses.Any((string s) => !IPAddress.TryParse(s, out var address) || address.AddressFamily != AddressFamily.InterNetwork || address.ToString() != s))
		{
			throw new InvalidDataException("La liste DNS IPv4 ne peut pas être restaurée fidèlement.");
		}
		return addresses;
	}

	internal static object List()
	{
		return (from n in NetworkInterface.GetAllNetworkInterfaces()
			where n.NetworkInterfaceType != NetworkInterfaceType.Loopback && Guid.TryParse(n.Id, out var _) && n.Supports(NetworkInterfaceComponent.IPv4)
			orderby n.OperationalStatus == OperationalStatus.Up descending
			select new
			{
				id = Guid.Parse(n.Id),
				name = n.Name,
				online = (n.OperationalStatus == OperationalStatus.Up),
				servers = (from a in n.GetIPProperties().DnsAddresses
					where a.AddressFamily == AddressFamily.InterNetwork
					select a.ToString()).ToArray(),
				backup = File.Exists(Backup(Guid.Parse(n.Id)))
			}).ToArray();
	}

	internal static async Task<string> Change(Guid id, bool restore, IWin32Window owner)
	{
		NetworkInterface adapter = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault((NetworkInterface n) => Guid.TryParse(n.Id, out var result) && result == id) ?? throw new InvalidOperationException("La carte sélectionnée a disparu. Actualise la liste.");
		string file = Backup(id);
		string[] array = Manual(id);
		bool flag = File.Exists(file);
		if (restore && !flag)
		{
			throw new InvalidOperationException("Aucune sauvegarde disponible pour cette carte.");
		}
		if (!restore && flag)
		{
			throw new InvalidOperationException("Une sauvegarde existe déjà. Restaure les DNS avant un nouvel essai.");
		}
		string[] desired = (restore ? Validate(JsonSerializer.Deserialize<string[]>(File.ReadAllText(file)) ?? throw new InvalidDataException("Sauvegarde DNS illisible.")) : Cloudflare);
		if (!restore && array.SequenceEqual(desired))
		{
			return "Cloudflare est déjà configuré sur cette carte.";
		}
		string label = ((desired.Length == 0) ? "automatiques (DHCP)" : string.Join(", ", desired));
		if (MessageBox.Show(owner, $"Carte : {adapter.Name}\nDNS IPv4 demandés : {label}\n\nCe réglage concerne toutes les applications de ce poste sur cette carte. Un DNS public peut empêcher la résolution des noms internes. Continuer ?", "Configuration DNS Windows", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
		{
			return "Modification annulée.";
		}
		if (!restore)
		{
			Directory.CreateDirectory(SessionStore.DirectoryPath);
			string text = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				File.WriteAllText(text, JsonSerializer.Serialize(array));
				File.Move(text, file);
			}
			finally
			{
				File.Delete(text);
			}
		}
		string text2 = ((desired.Length == 0) ? "-ResetServerAddresses" : ("-ServerAddresses @(" + string.Join(",", desired.Select((string ip) => "'" + ip + "'")) + ")"));
		string s = "$ErrorActionPreference='Stop';try { $a=Get-NetAdapter -IncludeHidden | Where-Object { $_.InterfaceGuid -eq [guid]'" + id.ToString("D") + "' }; if(@($a).Count -ne 1){exit 2}; $dns=Get-DnsClientServerAddress -InterfaceIndex $a.ifIndex -AddressFamily IPv4; if(!$dns){exit 3}; $dns | Set-DnsClientServerAddress " + text2 + " -ErrorAction Stop; exit 0 } catch {exit 1}";
		ProcessStartInfo startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe"), "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(s)))
		{
			UseShellExecute = true,
			Verb = "runas",
			WorkingDirectory = Environment.SystemDirectory,
			WindowStyle = ProcessWindowStyle.Hidden
		};
		try
		{
			using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("Impossible de lancer la configuration Windows.");
			await process.WaitForExitAsync();
			if (process.ExitCode != 0 || !Manual(id).SequenceEqual(desired))
			{
				throw new InvalidOperationException("Windows n’a pas confirmé le réglage. La sauvegarde reste disponible.");
			}
		}
		catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
		{
			if (!restore)
			{
				File.Delete(file);
			}
			return "Autorisation administrateur annulée.";
		}
		catch (Win32Exception)
		{
			throw new InvalidOperationException("Impossible de lancer la configuration DNS Windows. La sauvegarde reste disponible.");
		}
		if (restore)
		{
			File.Delete(file);
		}
		return $"{adapter.Name} · DNS IPv4 {(restore ? "restaurés" : "configurés")} : {label}.";
	}
}
