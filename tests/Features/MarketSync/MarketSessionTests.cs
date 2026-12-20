using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;
using Xunit;

namespace TradeFinder.Tests;

public class MarketSessionTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-session-");
    public void Dispose() => temp.Delete(true);

    private sealed class DelayedPlugin : IMarketPlugin
    {
        public string Id => "delayed";
        public string Name => "Delayed";
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken Cancellation { get; private set; }

        public async Task<Market> DownloadAsync(IReadOnlyDictionary<string, string> configuration, CancellationToken token)
        {
            Cancellation = token;
            Started.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            return SampleMarket.Create();
        }
    }

    [Fact]
    public async Task RestartCancelsPreviousProviderAndOnlyPublishesTheNewMarket()
    {
        var plugin = new DelayedPlugin();
        var storage = new Storage(temp.FullName);
        var settings = new Settings { SourceId = plugin.Id };
        var session = new MarketSession(storage, settings, null);
        session.Plugins.Sources.Add(new(plugin));
        var replacement = new ImmediatePlugin();
        session.Plugins.Sources.Add(new(replacement));
        var updates = new List<string>();
        session.MarketUpdated += () => updates.Add(Assert.Single(session.ActiveMarkets).Id);

        var first = session.RefreshAsync();
        await plugin.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(session.IsRefreshing);
        settings.SelectSource(replacement.Id);
        await session.RefreshAsync(restart: true);
        await first.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(plugin.Cancellation.IsCancellationRequested);
        Assert.False(session.IsRefreshing);
        Assert.Empty(session.Errors);
        Assert.Equal([replacement.Id], updates);
        Assert.Null(storage.LoadMarket(plugin.Id));
        Assert.NotNull(storage.LoadMarket(replacement.Id));
    }

    private sealed class ImmediatePlugin : IMarketPlugin
    {
        public string Id => "immediate";
        public string Name => "Immediate";
        public Task<Market> DownloadAsync(IReadOnlyDictionary<string, string> configuration, CancellationToken token) =>
            Task.FromResult(SampleMarket.Create());
    }
}
