using System.Diagnostics;
using System.Text.Json;

namespace TradeFinder;

internal sealed class ScriptPlugin(string path) : IMarketPlugin
{
    public string Name => Path.GetFileNameWithoutExtension(path);
    public string Id => $"plugin-{Name}";

    public async Task<Market> DownloadAsync(IReadOnlyDictionary<string, string> configuration, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        var start = new ProcessStartInfo(path, "--market-v1")
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(path)!,
            RedirectStandardOutput = true,
            RedirectStandardInput = true
        };
        using var process = Process.Start(start) ?? throw new IOException("Could not start market plugin.");
        try
        {
            process.StandardInput.Close();
            using var output = new MemoryStream();
            var buffer = new byte[81920];
            int count;
            while ((count = await process.StandardOutput.BaseStream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (output.Length + count > 32 * 1024 * 1024)
                    throw new InvalidDataException("Market plugin output exceeded 32 MiB.");
                output.Write(buffer, 0, count);
            }
            await process.WaitForExitAsync(timeout.Token);
            if (process.ExitCode != 0)
                throw new InvalidDataException($"Market plugin exited with code {process.ExitCode}.");
            output.Position = 0;
            return JsonSerializer.Deserialize(output, MarketJson.Default.Market)
                ?? throw new InvalidDataException("Market plugin returned no data.");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Market plugin took more than 60 seconds.");
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }
}
