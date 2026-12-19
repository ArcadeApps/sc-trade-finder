using TradeFinder;

public sealed class Sample : IMarketPlugin
{
    public string Id => "sample";
    public string Name => "Sample market";
    public IReadOnlyList<PluginField> Fields => [new("system", "Star system", Help: "Defaults to Stanton")];

    public Task<Market> DownloadAsync(IReadOnlyDictionary<string, string> configuration, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var system = configuration.GetValueOrDefault("system");
        if (string.IsNullOrWhiteSpace(system)) system = "Stanton";
        return Task.FromResult(new Market([
            new(1, "Demo Mine", system, OrbitName: "ArcCorp"),
            new(2, "Demo Port", system, OrbitName: "ArcCorp")
        ], [
            new(1, 7, "Gold", 100, 0, ScuBuy: 30),
            new(2, 7, "Gold", 0, 160, ScuSell: 20)
        ], 0));
    }
}
