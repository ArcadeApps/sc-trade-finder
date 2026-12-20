using System.Net;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Xunit;

namespace TradeFinder.Tests;

public class MarketSourceTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-markets-");
    public void Dispose() => temp.Delete(true);

    private sealed class Api(params string[] pages) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal($"https://sc-trade.tools/api/commodity/transactions?page={Calls}", request.RequestUri!.AbsoluteUri);
            Assert.Equal("test-token", Assert.Single(request.Headers.GetValues("token")));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(pages[Calls++]) });
        }
    }

    private const string Mine = """
        {"location":"Stanton > ArcCorp > Lyria","shop":"Mine","action":"SELLS","itemName":"Gold",
         "itemQuantityInScu":2,"price":200,"quantityInScu":30,"maxQuantityInScu":100}
        """;
    private const string Port = """
        {"location":"Stanton > ArcCorp","shop":"Area18","action":"BUYS","itemName":"Gold",
         "itemQuantityInScu":1,"price":150,"quantityInScu":80,"maxQuantityInScu":100}
        """;

    private static string Page(int index, string rows) => $$$"""
        {"content":[{{{rows}}}],"page":{"number":{{{index}}},"totalPages":2,"totalElements":3}}
        """;

    [Fact]
    public async Task ScTradePagesBecomeStablePlayerSideListings()
    {
        var reverse = Port.Replace("BUYS", "SELLS");
        var api = new Api(Page(0, $"{Mine},{Port}"), Page(1, reverse));
        using var client = new HttpClient(api);
        var market = (await ScTradeTools.Download("test-token", TestContext.Current.CancellationToken, client)).Validate();
        Assert.Equal(2, api.Calls);
        Assert.Equal(2, market.Prices.Length);
        var mine = Assert.Single(market.Terminals, t => t.Matches("Mine"));
        Assert.Equal("Stanton", mine.StarSystemName);
        Assert.Equal("ArcCorp", mine.GetOrbit().Name);
        Assert.True(market.Terminals[1].Matches("Area 18"));
        var route = Assert.Single(Routes.Rank(market, [], [mine.Id], 100, 100000, true));
        Assert.Equal(100, route.Buy);
        Assert.Equal(150, route.Sell);
        Assert.Equal(20, route.Quantity);
        Assert.Equal(1000, route.Profit);
        Assert.False(route.UnknownStock);
        Assert.Equal(0, route.SellTime);
        Assert.Equal(80, market.Prices[1].ScuBuy);

        using var reordered = new HttpClient(new Api(Page(0, $"{reverse},{Port}"), Page(1, Mine)));
        var next = await ScTradeTools.Download("test-token", TestContext.Current.CancellationToken, reordered);
        Assert.Equal(market.Prices.OrderBy(p => p.IdTerminal), next.Prices.OrderBy(p => p.IdTerminal));
    }

    [Fact]
    public async Task ScTradeDistinguishesUnknownSupplyFromFullShop()
    {
        var empty = Port.Replace("80", "100");
        var unknown = Mine.Replace("30", "null");
        using var client = new HttpClient(new Api(Page(0, $"{unknown},{empty}"), Page(1, Port.Replace("BUYS", "SELLS"))));
        var market = await ScTradeTools.Download("test-token", TestContext.Current.CancellationToken, client);
        Assert.Null(market.Prices[0].ScuBuy);
        Assert.Equal(0, market.Prices[1].ScuSell);
        Assert.Empty(Routes.Rank(market, [], [market.Terminals[0].Id], 100, 100000, true));
    }

    [Fact]
    public void InvalidMarketsCannotReplaceGoodData()
    {
        var market = TradingTests.Example();
        var price = market.Prices[0];
        Assert.Throws<InvalidDataException>(() => (market with { Terminals = [.. market.Terminals, market.Terminals[0]] }).Validate());
        Assert.Throws<InvalidDataException>(() => (market with { Prices = [price, price] }).Validate());
        Assert.Throws<InvalidDataException>(() => (market with { Prices = [price with { IdTerminal = 999 }] }).Validate());
        Assert.Throws<InvalidDataException>(() => (market with { Prices = [price with { PriceBuy = -1 }] }).Validate());
    }

    [Fact]
    public async Task ScTradeRejectsMissingTokenAndIncompletePages()
    {
        var api = new Api(Page(0, Mine), Page(1, Port));
        using var client = new HttpClient(api);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ScTradeTools.Download("", TestContext.Current.CancellationToken, client));
        Assert.Equal(0, api.Calls);
        await Assert.ThrowsAsync<InvalidDataException>(() => ScTradeTools.Download("test-token", TestContext.Current.CancellationToken, client));
    }

    [AvaloniaFact]
    public void SwitchingMarketsRestoresIndependentCachesSelectionsAndReports()
    {
        var storage = new Storage(temp.FullName);
        var original = TradingTests.Example();
        storage.SaveMarket(original);
        var settings = new Settings { Origin = 1, Destination = 2, Observations = [new(1, 1, "buy", 80, 123)] };
        var catalog = new PluginCatalog(storage);
        var source = catalog.Sources.Single(s => s.Id == ScTradeTools.Id);
        var dialog = new SettingsWindow(settings, storage: storage, catalog: catalog);
        dialog.Show();
        dialog.ShowPlugins();
        var list = dialog.FindControl<StackPanel>("PluginList")!;
        var configure = Assert.Single(list.GetLogicalDescendants().OfType<Button>(),
            b => b.IsVisible && Equals(b.Content, "Configure…"));
        Assert.Equal(ScTradeTools.Id, configure.Tag);
        var boxes = list.GetLogicalDescendants().OfType<CheckBox>().ToArray();
        Assert.True(boxes[0].IsChecked);
        Assert.False(boxes[1].IsChecked);
        boxes[0].IsChecked = false;
        boxes[1].IsChecked = true;
        var config = dialog.CreateConfiguration(source);
        config.Show();
        var input = Assert.Single(config.Inputs).Value;
        Assert.Equal('●', input.PasswordChar);
        input.Text = "session-key";
        dialog.SaveConfiguration(source, config);
        config.Close();
        Assert.Equal("uex", settings.SourceId);
        Assert.Empty(settings.Configuration(source));
        dialog.ApplyTo(settings);
        dialog.Close();
        Assert.Equal(ScTradeTools.Id, settings.SourceId);
        Assert.Equal("session-key", settings.Configuration(source)["token"]);
        Assert.Empty(settings.Observations);
        Assert.Equal(0, settings.Origin);
        Assert.Equal(0, settings.Destination);
        Assert.Null(storage.LoadMarket(settings.SourceId));
        settings.Origin = 2;
        settings.Apply([new(1, 1, "buy", 65, 123)]);
        storage.Save(settings);
        storage.SaveMarket(original with { FetchedAt = 456 }, settings.SourceId);
        Assert.DoesNotContain("session-key", File.ReadAllText(Path.Combine(temp.FullName, "companion.json")));
        var (saved, cache, error) = storage.Load();
        Assert.Null(error);
        Assert.Equal(456, cache!.FetchedAt);
        Assert.Empty(saved.Configuration(source));
        saved.SelectSource("uex");
        Assert.Equal(1, saved.Origin);
        Assert.Equal(2, saved.Destination);
        Assert.Equal(80, Assert.Single(saved.Observations).Price);
        Assert.Equal(original.FetchedAt, storage.LoadMarket(saved.SourceId)!.FetchedAt);
        saved.SelectSource(ScTradeTools.Id);
        Assert.Equal(2, saved.Origin);
        Assert.Equal(65, Assert.Single(saved.Observations).Price);
    }

    private static void InstallAssembly(Storage storage)
    {
        var folder = Directory.CreateDirectory(Path.Combine(storage.Plugins, "sample"));
        const string file = "Sample.TradePlugin.dll";
        File.Copy(Path.Combine(AppContext.BaseDirectory, "fixtures", file), Path.Combine(folder.FullName, file));
    }

    [AvaloniaFact]
    public async Task ManagedPluginLoadsAtRuntimeWithIsolatedConfigurationAndDraftChanges()
    {
        var storage = new Storage(temp.FullName);
        var catalog = new PluginCatalog(storage);
        catalog.Scan();
        Assert.Equal(2, catalog.Sources.Count);
        InstallAssembly(storage);
        File.WriteAllText(Path.Combine(storage.Plugins, "Broken.TradePlugin.dll"), "not an assembly");
        var settings = new Settings();
        var dialog = new SettingsWindow(settings, storage: storage, catalog: catalog);
        dialog.Show();
        dialog.ShowPlugins();
        catalog.Scan();
        Assert.Single(catalog.Errors);
        var source = Assert.Single(catalog.Sources, s => s.Id == "sample");
        var boxes = dialog.FindControl<StackPanel>("PluginList")!.GetLogicalDescendants().OfType<CheckBox>().ToArray();
        boxes.Single(b => Equals(b.Tag, "sample")).IsChecked = true;
        var config = dialog.CreateConfiguration(source);
        config.Show();
        Assert.Single(config.Inputs).Value.Text = "Pyro";
        dialog.SaveConfiguration(source, config);
        config.Close();
        Assert.Empty(settings.Configuration(source));
        Assert.Equal(["uex"], settings.ActiveIds);
        dialog.ApplyTo(settings);
        dialog.Close();
        storage.Save(settings);
        var saved = storage.Load().Settings;
        Assert.Equal(["uex", "sample"], saved.ActiveIds);
        Assert.Empty(saved.Configuration(catalog.Sources.First()));
        var market = await source.Download(saved.Configuration(source), TestContext.Current.CancellationToken);
        Assert.All(market.Terminals, t => Assert.Equal("Pyro", t.StarSystemName));
    }

    [AvaloniaFact]
    public async Task ConcurrentProvidersRankTogetherAndKeepFailedSourcesCache()
    {
        var storage = new Storage(temp.FullName);
        var demo = InstallDemo(storage);
        InstallAssembly(storage);
        var settings = new Settings { FilterMode = "advanced" };
        settings.EnableSources(["sample", "plugin-demo", ScTradeTools.Id]);
        settings.Origin = 1;
        storage.Save(settings);
        var window = new MainWindow(storage);
        window.Show();
        await window.RefreshMarket();
        var routes = window.FindControl<ListBox>("RouteList")!.Items.Cast<Route>().ToArray();
        Assert.Equal(["sample", "plugin-demo"], routes.Select(r => r.ProviderId));
        Assert.Equal([1200m, 1000m], routes.Select(r => r.Profit));
        Assert.Contains("sc-trade.tools", window.FindControl<TextBlock>("MarketError")!.Text);
        Assert.Contains("Sample market", window.FindControl<TextBlock>("Source")!.Text);
        Assert.NotNull(storage.LoadMarket("sample"));
        Assert.NotNull(storage.LoadMarket("plugin-demo"));
        Assert.Null(storage.LoadMarket("uex"));
        window.Stop();
        window.Close();

        File.Delete(demo);
        var offline = new MainWindow(storage);
        offline.Show();
        await offline.RefreshMarket();
        Assert.Equal(2, offline.FindControl<ListBox>("RouteList")!.Items.Count);
        Assert.Contains("cached", offline.FindControl<TextBlock>("MarketError")!.Text);
        offline.Stop();
        offline.Close();
    }

    [Fact]
    public void ReadingReportsDoesNotCreateProviderSettings()
    {
        var settings = new Settings { FilterMode = "advanced", Origin = 1 };
        settings.EnableSources(["uex", "sample"]);
        var planner = new Planner(settings);
        planner.SetMarkets([new("uex", "UEX", TradingTests.Example()), new("sample", "Sample", TradingTests.Example())]);

        Assert.Equal(2, planner.Ranked.Length);
        Assert.Empty(settings.Reports("sample"));
        Assert.Empty(settings.OtherSources);

        var report = new Observation(1, 1, "buy", 80, 200001);
        settings.Apply([report], "sample");
        Assert.Equal(report, Assert.Single(settings.Reports("sample")));
        Assert.Empty(settings.Observations);
        settings.RemoveReport("sample", report);
        Assert.Empty(settings.Reports("sample"));
    }

    [Fact]
    public void EqualProfitsUseDestinationNameThenProviderOrder()
    {
        var settings = new Settings { FilterMode = "advanced", Origin = 1, SameSystem = false, Cargo = 10 };
        settings.EnableSources(["uex", "sample"]);
        var market = TradingTests.Example();
        market.Prices[2] = market.Prices[2] with { PriceSell = 150 };
        var planner = new Planner(settings);
        planner.SetMarkets([new("uex", "UEX", market), new("sample", "Sample", market)]);

        Assert.Equal([("Admin", "uex"), ("Admin", "sample"), ("Far away", "uex"), ("Far away", "sample")],
            planner.Ranked.Select(r => (r.Destination.Name, r.ProviderId)));
    }

    [Fact]
    public void MatchingTerminalNamesSharePickersButPricesOverridesAndSelectionsStayIndependent()
    {
        var settings = new Settings { Origin = 1, Destination = 2, FilterMode = "advanced", BetweenTerminals = true };
        settings.EnableSources(["uex", "sample"]);
        var planner = new Planner(settings);
        var original = TradingTests.Example();
        var other = TradingTests.Example();
        other.Prices[0] = other.Prices[0] with { PriceBuy = 130 };
        other.Prices[1] = other.Prices[1] with { PriceSell = 190 };
        ProviderMarket[] markets = [new("uex", "UEX", original), new("sample", "Sample", other)];
        planner.SetMarkets(markets);
        Assert.Equal(3, planner.Terminals.Length);
        Assert.Equal([1200m, 1000m], planner.Ranked.Select(r => r.Profit));
        planner.SelectRoute(planner.Ranked[1]);
        settings.Apply([new(1, 1, "buy", 80, 200001)], "sample");
        planner.SetMarkets(markets);
        Assert.Equal("uex", planner.Active!.ProviderId);
        Assert.Equal(1000, planner.Active.Profit);
        Assert.Equal(2200, planner.Ranked[0].Profit);
        Assert.True(planner.Ranked[0].Local);
        Assert.False(planner.Active.Local);
        settings.FilterMode = "simple";
        planner.Detect(new("Area18"));
        Assert.Equal(2, planner.Ranked.Length);
        other.Terminals[0] = other.Terminals[0] with { Name = "Elsewhere", CityName = null };
        planner.SetMarkets(markets);
        Assert.Equal("uex", Assert.Single(planner.Ranked).ProviderId);
        Assert.Equal(4, planner.Terminals.Length);
    }

    [Fact]
    public void LatePrimaryMarketKeepsTheSelectedSecondaryRouteAndLocation()
    {
        var settings = new Settings { FilterMode = "advanced" };
        settings.EnableSources(["uex", "sample"]);
        var planner = new Planner(settings);
        var secondary = new ProviderMarket("sample", "Sample", TradingTests.Example());
        planner.SetMarkets([secondary]);
        var origin = planner.Terminals.Single(t => t.Name == "TDD");
        planner.SelectSystem(origin.StarSystemName);
        planner.SelectOrbit(origin.GetOrbit().Key);
        planner.SelectTerminal(origin.Id);
        planner.SelectRoute(Assert.Single(planner.Ranked));
        planner.SetMarkets([new("uex", "UEX", TradingTests.Example()), secondary]);
        Assert.Equal(1, planner.Origin!.Id);
        Assert.Equal(2, planner.Ranked.Length);
        Assert.Equal("sample", planner.Active!.ProviderId);
    }

    private static string InstallDemo(Storage storage)
    {
        Directory.CreateDirectory(storage.Plugins);
        var file = OperatingSystem.IsWindows() ? "demo.market.cmd" : "demo.market";
        var path = Path.Combine(storage.Plugins, file);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "fixtures", file), path);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    [AvaloniaFact]
    public async Task PluginRefreshAndFailuresKeepLastGoodMarket()
    {
        var storage = new Storage(temp.FullName);
        var path = InstallDemo(storage);
        var settings = new Settings { FilterMode = "advanced" };
        settings.SelectSource("plugin-demo");
        settings.Origin = 1;
        storage.Save(settings);
        var window = new MainWindow(storage);
        window.Show();
        await window.RefreshMarket();
        Assert.Equal("demo", window.FindControl<Button>("SourceLink")!.Content);
        Assert.Equal("+1,000", window.FindControl<TextBlock>("Profit")!.Text);
        var market = storage.Load().Market!;
        Assert.True(market.FetchedAt > 0);
        foreach (var script in new[] { "exit 2", "echo invalid", "echo '{\"terminals\":[],\"prices\":[]}'" })
        {
            File.WriteAllText(path, OperatingSystem.IsWindows()
                ? "@echo off\r\n" + script.Replace("'", "")
                : "#!/bin/sh\n" + script);
            await window.RefreshMarket();
            Assert.True(window.FindControl<TextBlock>("MarketError")!.IsVisible);
            Assert.Equal(market.FetchedAt, storage.Load().Market!.FetchedAt);
            Assert.Equal("+1,000", window.FindControl<TextBlock>("Profit")!.Text);
        }
        window.Stop();
        window.Close();
        File.Delete(path);
        var reopened = new MainWindow(storage);
        reopened.Show();
        await reopened.RefreshMarket();
        Assert.Contains("missing", reopened.FindControl<TextBlock>("MarketError")!.Text);
        Assert.Equal("+1,000", reopened.FindControl<TextBlock>("Profit")!.Text);
        reopened.Stop();
        reopened.Close();
    }

    [Fact]
    public void ScriptDiscoveryUsesPlatformExtensionsAndStableSourceIds()
    {
        var storage = new Storage(temp.FullName);
        Directory.CreateDirectory(storage.Plugins);
        foreach (var file in new[] { "native.market.exe", "demo.market.CMD", "demo.market",
            "other.exe", "bad&name.market.cmd", "bad&name.market" })
            File.WriteAllText(Path.Combine(storage.Plugins, file), "");

        var catalog = new PluginCatalog(storage);
        catalog.Scan();
        var ids = catalog.Sources.Select(s => s.Id).Where(id => id.StartsWith("plugin-")).Order().ToArray();
        if (OperatingSystem.IsWindows()) Assert.Equal(["plugin-demo", "plugin-native"], ids);
        else Assert.Equal(["plugin-demo"], ids);
        Assert.Contains("bad&name", Assert.Single(catalog.Errors));
    }

    [Fact]
    public async Task PluginDiscoveryDoesNotExecuteAndRefreshCanBeCancelled()
    {
        var storage = new Storage(temp.FullName);
        var path = InstallDemo(storage);
        File.WriteAllText(path, OperatingSystem.IsWindows()
            ? "@echo off\r\necho started >started\r\nping -n 21 127.0.0.1 >nul"
            : "#!/bin/sh\ntouch started\nexec sleep 20");
        var catalog = new PluginCatalog(storage);
        catalog.Scan();
        var plugin = catalog.Sources.Single(s => s.Id == "plugin-demo");
        var started = Path.Combine(storage.Plugins, "started");
        Assert.False(File.Exists(started));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var task = plugin.Download(new Dictionary<string, string>(), stop.Token);
        while (!File.Exists(started)) await Task.Delay(10, stop.Token);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken));
    }
}
