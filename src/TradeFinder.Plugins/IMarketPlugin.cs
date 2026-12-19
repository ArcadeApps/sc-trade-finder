namespace TradeFinder;

public sealed record PluginField(string Key, string Label, bool Secret = false, string? Help = null);

public interface IMarketPlugin
{
    string Id { get; }
    string Name { get; }
    Uri? Website => null;
    IReadOnlyList<PluginField> Fields => [];
    Task<Market> DownloadAsync(IReadOnlyDictionary<string, string> configuration, CancellationToken token);
}
