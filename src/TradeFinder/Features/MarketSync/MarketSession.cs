using TradeFinder.Shared;

namespace TradeFinder.Features.MarketSync;

internal sealed record ProviderMarket(string Id, string Name, Market Data);

// The UI thread owns the session. Only plugin downloads and disk writes run on workers.
internal sealed class MarketSession : IDisposable
{
    private readonly Storage storage;
    private readonly Settings settings;
    private readonly Dictionary<string, Market> markets = [];
    private readonly List<string> errors = [];
    private CancellationTokenSource? refresh;

    public PluginCatalog Plugins { get; }
    public bool IsRefreshing => refresh != null;
    public IReadOnlyList<string> Errors => errors;
    public event Action? MarketUpdated;
    public event Action? StatusChanged;
    public event Action<string>? Warning;

    public MarketSession(Storage storage, Settings settings, Market? cache, PluginCatalog? plugins = null)
    {
        this.storage = storage;
        this.settings = settings;
        Plugins = plugins ?? new(storage);
        Plugins.Scan();
        if (cache != null) markets[settings.SourceId] = cache;
    }

    private MarketSource? Provider(string id) => Plugins.Sources.Find(s => s.Id == id);
    public string ProviderName(string id) => Provider(id)?.Name ?? id;
    public Market? GetMarket(string id) => markets.GetValueOrDefault(id);
    public string Label => settings.AdditionalSources.Length == 0 ? ProviderName(settings.SourceId)
        : $"{settings.ActiveIds.Length} providers";
    public Uri? Website => Provider(settings.SourceId)?.Website;

    public IEnumerable<ProviderMarket> ActiveMarkets => settings.ActiveIds
        .Where(markets.ContainsKey).Select(id => new ProviderMarket(id, ProviderName(id), markets[id]));

    public void LoadCaches()
    {
        foreach (var id in settings.ActiveIds)
        {
            if (markets.ContainsKey(id)) continue;
            try
            {
                if (storage.LoadMarket(id) is { } cache) markets[id] = cache;
            }
            catch (Exception ex) { Warning?.Invoke($"Could not load {ProviderName(id)} cache. {ex.Message}"); }
        }
    }

    public void Dispose() => Stop();

    public void Stop()
    {
        refresh?.Cancel();
        refresh = null;
    }

    public async Task RefreshAsync(bool restart = false)
    {
        if (IsRefreshing && !restart) return;
        Stop();
        using var current = new CancellationTokenSource();
        refresh = current;
        errors.Clear();
        try
        {
            StatusChanged?.Invoke();
            await Task.WhenAll(settings.ActiveIds.Select(id => RefreshOne(id, current.Token)));
        }
        finally
        {
            if (refresh == current)
            {
                refresh = null;
                StatusChanged?.Invoke();
            }
        }
    }

    private async Task RefreshOne(string id, CancellationToken cancellation)
    {
        Market market;
        try
        {
            var source = Provider(id) ?? throw new InvalidOperationException("Plugin missing. Check Settings → Plugins.");
            var config = source.Configuration(settings);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            var token = timeout.Token;
            market = await Task.Run(() => source.Download(config, token), token).WaitAsync(token);
            token.ThrowIfCancellationRequested();
        }
        catch (Exception ex)
        {
            if (cancellation.IsCancellationRequested) return;
            var error = ex is OperationCanceledException ? "Request timed out." : ex.Message;
            errors.Add($"{ProviderName(id)} refresh failed. {error}" +
                (markets.ContainsKey(id) ? " Showing cached data." : ""));
            StatusChanged?.Invoke();
            return;
        }

        markets[id] = market;
        MarketUpdated?.Invoke();
        try { await Task.Run(() => storage.SaveMarket(market, id)); }
        catch (Exception ex)
        {
            if (!cancellation.IsCancellationRequested)
                Warning?.Invoke($"Could not cache {ProviderName(id)}. {ex.Message}");
        }
    }
}
