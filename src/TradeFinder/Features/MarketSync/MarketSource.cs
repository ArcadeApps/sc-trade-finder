using TradeFinder.Shared;

namespace TradeFinder.Features.MarketSync;

internal sealed class MarketSource(IMarketPlugin plugin)
{
    public string Id { get; } = plugin.Id;
    public string Name { get; } = plugin.Name;
    public Uri? Website { get; } = plugin.Website is { IsAbsoluteUri: true, Scheme: "https" } url ? url : null;
    public PluginField[] Fields { get; } = plugin.Fields.ToArray();

    internal Dictionary<string, string> Configuration(Settings settings)
    {
        Dictionary<string, string> values = [];
        foreach (var field in Fields)
        {
            var options = field.Secret ? settings.PluginSecrets : settings.PluginOptions;
            if (options.GetValueOrDefault(Id)?.TryGetValue(field.Key, out var value) == true)
                values[field.Key] = value;
        }
        return values;
    }

    public async Task<Market> Download(IReadOnlyDictionary<string, string> config, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var market = await plugin.DownloadAsync(config, token);
        token.ThrowIfCancellationRequested();
        return market.Validate() with { FetchedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
    }
}
