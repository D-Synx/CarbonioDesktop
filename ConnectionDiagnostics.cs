using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CarbonioDesktop;

internal static class ConnectionDiagnostics
{
	internal static string Explain(Exception e)
	{
		if (e is HttpRequestException { HttpRequestError: var httpRequestError })
		{
			switch (httpRequestError)
			{
			case HttpRequestError.NameResolutionError:
				return "Échec de résolution du nom du serveur ou du proxy. Compare les DNS actifs sur les deux postes.";
			case HttpRequestError.SecureConnectionError:
				return "Échec TLS. Vérifie la date du PC, le nom du serveur et la chaîne de certificats avec le support.";
			case HttpRequestError.ProxyTunnelError:
				return "Échec du tunnel proxy. Vérifie le proxy Windows, le PAC et les autorisations du réseau.";
			case HttpRequestError.ConnectionError:
				return "Connexion réseau impossible. Compare le routage, le proxy et les règles de pare-feu avec le poste fonctionnel.";
			}
		}
		else
		{
			if (e is MailServerException ex2)
			{
				string text = $"Réponse Carbonio HTTP {(int)ex2.Status}. ";
				HttpStatusCode status = ex2.Status;
				bool flag = ((status == HttpStatusCode.Unauthorized || status == HttpStatusCode.Forbidden) ? true : false);
				return text + (flag ? "Vérifie la validité de la clé mobile, du compte et du second facteur." : "Vérifie la disponibilité du service mobile.");
			}
			if (e is OperationCanceledException)
			{
				return "Tentative interrompue ou délai dépassé.";
			}
			if (e is JsonException)
			{
				return "La réponse reçue ne correspond pas au format attendu du service mobile.";
			}
		}
		return "L’étape n’a pas abouti. Consulte les résultats du diagnostic.";
	}

	internal static async Task Run(Uri server, bool direct, Action<string> log, CancellationToken cancel)
	{
		log($"Analyse de {server.Authority} · {(direct ? "connexion directe" : "proxy système")}.");
		try
		{
			IEnumerable<IPAddress> values = (from n in NetworkInterface.GetAllNetworkInterfaces()
				where n.OperationalStatus == OperationalStatus.Up
				select n).SelectMany((NetworkInterface n) => n.GetIPProperties().DnsAddresses).Distinct();
			log("Serveurs DNS des interfaces actives : " + string.Join(", ", values));
		}
		catch (NetworkInformationException)
		{
			log("Liste des DNS indisponible.");
		}
		using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
		{
			timeout.CancelAfter(TimeSpan.FromSeconds(4L));
			try
			{
				log("Résolution locale : " + string.Join(", ", (await Dns.GetHostAddressesAsync(server.IdnHost, timeout.Token)).Select((IPAddress a) => a.ToString())));
			}
			catch (SocketException ex2)
			{
				log("DNS local : " + ex2.SocketErrorCode.ToString() + ". Vérifie le DNS attribué par le réseau et compare avec le poste fonctionnel.");
			}
			catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
			{
				log("DNS local : délai dépassé.");
			}
		}
		using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
		{
			timeout.CancelAfter(TimeSpan.FromSeconds(4L));
			try
			{
				using TcpClient socket = new TcpClient();
				await socket.ConnectAsync(server.IdnHost, server.Port, timeout.Token);
				log($"TCP direct vers le port {server.Port} : connexion établie.");
			}
			catch (SocketException ex4)
			{
				log($"TCP direct : {ex4.SocketErrorCode}. Un réseau imposant un proxy peut refuser cette sonde directe.");
			}
			catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
			{
				log("TCP direct : délai dépassé. Vérifie le chemin réseau.");
			}
		}
		using HttpClient http = new HttpClient(new HttpClientHandler
		{
			UseProxy = !direct,
			UseCookies = false,
			AllowAutoRedirect = false
		})
		{
			Timeout = TimeSpan.FromSeconds(8L),
			MaxResponseContentBufferSize = 65536L
		};
		try
		{
			using HttpResponseMessage response = await http.GetAsync(new Uri(server, "/zx/auth/supported"), cancel);
			log($"HTTPS avec validation du certificat : réponse HTTP {(int)response.StatusCode}.");
			if (!response.IsSuccessStatusCode)
			{
				log((response.StatusCode == HttpStatusCode.ProxyAuthenticationRequired) ? "Le proxy demande une authentification." : "Vérifie la publication du service mobile et les règles du proxy.");
				return;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancel));
			JsonElement value = jsonDocument.RootElement;
			log((value.ValueKind == JsonValueKind.Object && jsonDocument.RootElement.TryGetProperty("authMethods", out value)) ? "Le service mobile répond. La validité de la clé se vérifie lors de la connexion." : "Réponse inattendue : vérifie l’adresse du serveur, un éventuel portail captif ou proxy.");
		}
		catch (Exception ex6) when (ex6 is HttpRequestException or JsonException or OperationCanceledException)
		{
			cancel.ThrowIfCancellationRequested();
			log(Explain(ex6));
		}
	}
}
