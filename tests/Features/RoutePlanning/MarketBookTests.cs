using TradeFinder.Features.MarketSync;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;
using Xunit;

namespace TradeFinder.Tests;

public class MarketBookTests
{
    [Fact]
    public void ReadingReportsDoesNotCreateProviderSettings()
    {
        var settings = new Settings { FilterMode = "advanced", Origin = 1 };
        settings.EnableSources(["uex", "sample"]);
        var planner = new Planner(settings);
        planner.SetMarkets([new("uex", "UEX", SampleMarket.Create()), new("sample", "Sample", SampleMarket.Create())]);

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
        var market = SampleMarket.Create();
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
        var original = SampleMarket.Create();
        var other = SampleMarket.Create();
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
        var secondary = new ProviderMarket("sample", "Sample", SampleMarket.Create());
        planner.SetMarkets([secondary]);
        var origin = planner.Terminals.Single(t => t.Name == "TDD");
        planner.SelectSystem(origin.StarSystemName);
        planner.SelectOrbit(origin.GetOrbit().Key);
        planner.SelectTerminal(origin.Id);
        planner.SelectRoute(Assert.Single(planner.Ranked));
        planner.SetMarkets([new("uex", "UEX", SampleMarket.Create()), secondary]);
        Assert.Equal(1, planner.Origin!.Id);
        Assert.Equal(2, planner.Ranked.Length);
        Assert.Equal("sample", planner.Active!.ProviderId);
    }
}
