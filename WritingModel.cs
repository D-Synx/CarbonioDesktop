using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using LLama;
using LLama.Common;
using LLama.Native;
using LLama.Sampling;

namespace CarbonioDesktop;

internal static class WritingModel
{
    internal const string Name = "Chocolatine-2-4B-Instruct-DPO-v2.1.i1-Q4_K_M.gguf";
    private const long Size = 2497280832L;
    private const string Digest = "e4cac4bdc1a5a38e26b2755c3b17fb6d3ed5761b19c4d90b4530a8af8db47278";
    private static readonly string Folder = Path.Combine(SessionStore.DirectoryPath, "Models");
    internal static readonly string ModelPath = Path.Combine(Folder, Name);
    internal static bool Installed => new FileInfo(ModelPath) is { Exists: true, Length: Size };
    private static readonly HttpClient Client = new() { Timeout = Timeout.InfiniteTimeSpan };

    internal static async Task Install(IProgress<int> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Installed) return;
        Directory.CreateDirectory(Folder);
        string temporary = ModelPath + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            using var response = await Client.GetAsync("https://huggingface.co/mradermacher/Chocolatine-2-4B-Instruct-DPO-v2.1-i1-GGUF/resolve/main/" + Name, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is long length && length != Size)
                throw new InvalidDataException("Taille du modèle inattendue.");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
            long total = 0;
            int previous = -1;
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
            {
                byte[] buffer = new byte[131072];
                while (true)
                {
                    timeout.CancelAfter(TimeSpan.FromMinutes(2));
                    int count = await input.ReadAsync(buffer, timeout.Token);
                    if (count == 0) break;
                    total += count;
                    if (total > Size) throw new InvalidDataException("Fichier trop volumineux.");
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0,count), timeout.Token);
                    int percent = (int)(100 * total / Size);
                    if (percent != previous) { progress.Report(percent); previous = percent; }
                }
            }
            if (total != Size || !Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(Digest))
                throw new InvalidDataException("Le fichier reçu ne correspond pas au modèle attendu.");
            token.ThrowIfCancellationRequested();
            File.Move(temporary, ModelPath, overwrite:true);
        }
        finally { File.Delete(temporary); }
    }

    private static readonly Lazy<bool> NativePaths = new(() =>
    {
        if (AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") is string paths)
            foreach (var path in paths.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                if (Directory.Exists(Path.Combine(path,"runtimes")))
                    NativeLibraryConfig.All.WithSearchDirectory(path);
        return true;
    });

    internal static async Task<string> Generate(string system, string request, CancellationToken token)
    {
        if (!Installed) throw new InvalidOperationException("Télécharge Chocolatine dans les paramètres de rédaction.");
        _ = NativePaths.Value;
        var parameters = new ModelParams(ModelPath) { ContextSize = 3072, GpuLayerCount = 0, Threads = Math.Clamp(Environment.ProcessorCount / 2,1,6) };
        using var weights = LLamaWeights.LoadFromFile(parameters);
        token.ThrowIfCancellationRequested();
        var template = new LLamaTemplate(weights) { AddAssistant = true };
        template.Add("system", system);
        template.Add("user", request);
        var prompt = Encoding.UTF8.GetString(template.Apply());
        var executor = new StatelessExecutor(weights, parameters);
        var text = new StringBuilder();
        var options = new InferenceParams { MaxTokens = 384, SamplingPipeline = new DefaultSamplingPipeline { Temperature = 0.15f }, AntiPrompts = new[] { "<|im_end|>", "<|im_start|>" } };
        await foreach (var part in executor.InferAsync(prompt, options, token)) text.Append(part);
        return text.ToString().Trim();
    }
}
