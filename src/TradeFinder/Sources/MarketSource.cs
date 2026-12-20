using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;

namespace TradeFinder;

internal sealed class MarketSource(IMarketPlugin plugin)
{
    public const string DefaultId = "uex";
    public string Id { get; } = plugin.Id;
    public string Name { get; } = plugin.Name;
    public Uri? Website { get; } = plugin.Website is { IsAbsoluteUri: true, Scheme: "https" } url ? url : null;
    public PluginField[] Fields { get; } = plugin.Fields.ToArray();

    public async Task<Market> Download(IReadOnlyDictionary<string, string> config, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var market = await plugin.DownloadAsync(config, token);
        token.ThrowIfCancellationRequested();
        return market.Validate() with { FetchedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
    }
}

internal sealed class PluginCatalog(Storage storage)
{
    private readonly HashSet<string> loaded = [];
    public List<MarketSource> Sources { get; } = [new(new Uex()), new(new ScTradeTools())];
    public List<string> Errors { get; } = [];

    public void Scan()
    {
        if (!Directory.Exists(storage.Plugins)) return;
        try
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden };
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            foreach (var path in Directory.EnumerateFiles(storage.Plugins, "*", options).Order(StringComparer.Ordinal))
            {
                bool script = ScriptPlugin.IsSupported(path);
                if (!script && !path.EndsWith(".TradePlugin.dll", comparison)) continue;
                if (!loaded.Add(path)) continue;
                try
                {
                    var source = new MarketSource(script ? new ScriptPlugin(path) : Load(path));
                    if (!Regex.IsMatch(source.Id, @"\A[a-z0-9][a-z0-9_-]{0,54}\z") || string.IsNullOrWhiteSpace(source.Name)
                        || !script && source.Id.StartsWith("plugin-", StringComparison.Ordinal)
                        || script && !Regex.IsMatch(source.Name, @"\A[a-z0-9][a-z0-9_-]{0,47}\z"))
                        throw new InvalidDataException("Invalid plugin name or ID.");
                    if (Sources.Any(s => s.Id == source.Id)) throw new InvalidDataException($"Duplicate ID '{source.Id}'.");
                    if (source.Fields.Any(f => string.IsNullOrWhiteSpace(f.Key) || string.IsNullOrWhiteSpace(f.Label)) ||
                        source.Fields.Select(f => f.Key).Distinct().Count() != source.Fields.Length)
                        throw new InvalidDataException("Invalid or duplicate configuration field.");
                    Sources.Add(source);
                }
                catch (Exception ex) { Errors.Add($"{Path.GetFileName(path)} · {ex.GetBaseException().Message}"); }
            }
        }
        catch (Exception ex) { Errors.Add($"Could not scan plugins. {ex.Message}"); }
    }

    private static IMarketPlugin Load(string path)
    {
        var context = new PluginContext(path);
        Assembly assembly;
        if (OperatingSystem.IsWindows())
        {
            // Loading from the path would lock the plugin DLL until the app exits.
            using var stream = File.OpenRead(path);
            assembly = context.LoadFromStream(stream);
        }
        else assembly = context.LoadFromAssemblyPath(path);
        var type = assembly.GetExportedTypes().Single(t => !t.IsAbstract && typeof(IMarketPlugin).IsAssignableFrom(t));
        return (IMarketPlugin)Activator.CreateInstance(type)!;
    }

    // Share the contract with the host and resolve private dependencies beside the plugin.
    private sealed class PluginContext(string path) : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver resolver = new(path);
        protected override Assembly? Load(AssemblyName name)
        {
            var contract = typeof(IMarketPlugin).Assembly;
            if (name.Name == contract.GetName().Name) return contract;
            return resolver.ResolveAssemblyToPath(name) is { } file ? LoadFromAssemblyPath(file) : null;
        }
        protected override nint LoadUnmanagedDll(string name) =>
            resolver.ResolveUnmanagedDllToPath(name) is { } file ? LoadUnmanagedDllFromPath(file) : 0;
    }
}
