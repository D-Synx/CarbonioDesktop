using System.Diagnostics;
using System.IO.Compression;
using System.Media;
using System.Security.Cryptography;

namespace CarbonioDesktop;

internal static class PiperVoice
{
    private const string EngineUrl = "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip";
    private const string ModelUrl = "https://huggingface.co/rhasspy/piper-voices/resolve/0c9c5d340496a47205a799eb046aab69334a88e9/fr/fr_FR/siwis/medium/";
    private const string ModelName = "fr_FR-siwis-medium.onnx";
    private const string ModelHash = "641d1ab097da2b81128c076810edb052b385decc8be3381814802a64a73baf99";
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CarbonioDesktop", "Models", "piper-siwis-v1");
    private static readonly string Engine = Path.Combine(Root, "piper", "piper.exe");
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    private static readonly SemaphoreSlim InstallLock = new(1);
    private static readonly SemaphoreSlim PlaybackLock = new(1);
    internal static bool Installed => File.Exists(Engine) && File.Exists(Path.Combine(Root, ModelName)) &&
        File.Exists(Path.Combine(Root, ModelName + ".json"));

    internal static async Task Install(CancellationToken token)
    {
        await InstallLock.WaitAsync(token);
        string staging = Root + "." + Guid.NewGuid().ToString("N");
        try
        {
            if (Installed) return;
            Directory.CreateDirectory(staging);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(6));
            string zip = Path.Combine(staging, "engine.zip");
            await Download(EngineUrl, zip, 128 * 1024 * 1024, timeout.Token);
            await Task.Run(() => ZipFile.ExtractToDirectory(zip, staging), timeout.Token);
            File.Delete(zip);
            string model = Path.Combine(staging, ModelName);
            await Download(ModelUrl + ModelName, model, 80 * 1024 * 1024, timeout.Token);
            await using (var stream = File.OpenRead(model))
            {
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, timeout.Token));
                if (!hash.Equals(ModelHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Le fichier de voix Piper ne correspond pas à l’empreinte attendue.");
            }
            await Download(ModelUrl + ModelName + ".json", model + ".json", 64 * 1024, timeout.Token);
            if (!File.Exists(Path.Combine(staging, "piper", "piper.exe")))
                throw new InvalidDataException("Le moteur Piper est absent de l’archive.");
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
            Directory.Move(staging, Root);
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
            finally { InstallLock.Release(); }
        }
    }

    private static async Task Download(string url, string path, int limit, CancellationToken token)
    {
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(limit, token);
        await using var target = File.Create(path);
        await response.Content.CopyToAsync(target, token);
    }

    internal static async Task Speak(string text, Func<bool> isCurrent, CancellationToken token)
    {
        if (!Installed) throw new InvalidOperationException("Téléchargez Piper · SIWIS Medium dans les paramètres des rappels.");
        await PlaybackLock.WaitAsync(token);
        string output = Path.Combine(Path.GetTempPath(), "carbonio-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            if (!isCurrent()) return;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            var start = new ProcessStartInfo(Engine)
            {
                WorkingDirectory = Path.GetDirectoryName(Engine)!,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                StandardInputEncoding = new System.Text.UTF8Encoding(false)
            };
            foreach (string arg in new[] { "--model", Path.Combine(Root, ModelName), "--output_file", output })
                start.ArgumentList.Add(arg);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Piper ne démarre pas.");
            try
            {
                await process.StandardInput.WriteLineAsync(text.AsMemory(), timeout.Token);
                process.StandardInput.Close();
                await process.WaitForExitAsync(timeout.Token);
            }
            finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            if (process.ExitCode != 0 || !File.Exists(output))
                throw new InvalidOperationException("Piper n’a pas pu générer le rappel audio.");
            if (!isCurrent()) return;
            await Task.Run(() =>
            {
                using var player = new SoundPlayer(output);
                player.PlaySync();
            }, token);
        }
        finally
        {
            try { File.Delete(output); }
            finally { PlaybackLock.Release(); }
        }
    }
}
