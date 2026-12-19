using Xunit;

namespace TradeFinder.Tests;

public class TradingTests
{
    internal static Market Example() => new([
        new(1, "TDD", "Stanton", PlanetName: "ArcCorp", IdPlanet: 4, OrbitName: "ArcCorp", IdOrbit: 4, CityName: "Area 18"),
        new(2, "Admin", "Stanton", PlanetName: "ArcCorp", IdPlanet: 4, OrbitName: "ArcCorp Lagrange Point 1", IdOrbit: 326, SpaceStationName: "Area18"),
        new(3, "Far away", "Pyro", OrbitName: "ArcCorp", IdOrbit: 4),
        new(4, "Unavailable", "Stanton", IsAvailableLive: 0),
        new(5, "Closed", "Stanton", IsAvailable: 0)
    ], [
        new(1, 1, "Gold", 100, 300, 30, null, 100),
        new(2, 1, "Gold", 0, 150, null, 20, 200),
        new(3, 1, "Gold", 0, 200, null, 40, 100),
        new(4, 1, "Gold", 0, 900),
        new(5, 1, "Gold", 0, 1000)
    ], 1000);

    [Theory]
    [InlineData(0, 10000, 0)]
    [InlineData(10, 0, 0)]
    [InlineData(10, 999, 9)]
    [InlineData(13, 10000, 13)]
    [InlineData(60, 10000, 20)]
    public void BudgetCargoAndReportedStockLimitWholeUnits(int cargo, int budget, int quantity)
    {
        var ranked = Routes.Rank(Example(), [], [1], cargo, budget, true);
        if (quantity == 0) { Assert.Empty(ranked); return; }
        var route = Assert.Single(ranked);
        Assert.Equal(quantity, route.Quantity);
        Assert.Equal(quantity * 100, route.Cost);
        Assert.Equal(quantity * 50, route.Profit);
        Assert.Equal(50, route.Margin);
        Assert.False(route.UnknownStock);
        Assert.False(route.Local);
    }

    [Theory]
    [InlineData(0, 10, 0, false)]
    [InlineData(10, 0, 0, false)]
    [InlineData(4, 10, 4, false)]
    [InlineData(null, 10, 10, true)]
    [InlineData(-1, -1, 20, true)]
    public void StockIsIndependentOfLocalPrice(int? supply, int? demand, int expected, bool unknown)
    {
        var market = Example();
        market.Prices[0] = market.Prices[0] with { ScuBuy = supply };
        market.Prices[1] = market.Prices[1] with { ScuSell = demand };
        var route = Routes.Rank(market, [new(1, 1, "buy", 90, 110000)], [1], 20, 10000, true).SingleOrDefault();
        Assert.Equal(expected, route?.Quantity ?? 0);
        if (route != null) Assert.Equal(unknown, route.UnknownStock);
    }

    [Fact]
    public void LatestNewerReportWinsPerSideAndUexWinsTies()
    {
        Observation[] overrides = [new(1, 1, "buy", 90, 100001), new(1, 1, "buy", 95, 100002),
            new(1, 1, "buy", -1, 110000), new(2, 1, "sell", 170, 200000)];
        var route = Assert.Single(Routes.Rank(Example(), overrides, [1], 10, 10000, true));
        Assert.Equal(95, route.Buy);
        Assert.Equal(100002, route.BuyTime);
        Assert.Equal(150, route.Sell);
        Assert.Equal(200000, route.SellTime);
        Assert.True(route.Local);
    }

    [Fact]
    public void MissingPairsAreAddedOnceWithoutChangingTheBaseline()
    {
        var market = Example();
        var copy = market with { Prices = market.Prices[1..] };
        Observation[] overrides = [new(1, 1, "buy", 100, 140000), new(1, 1, "buy", 90, 160000),
            new(1, 1, "sell", 900, 190000), new(1, 8, "buy", 100, 110000)];
        var route = Assert.Single(Routes.Rank(copy, overrides, [1], 5, 1000, true));
        Assert.Equal(300, route.Profit);
        Assert.True(route.UnknownStock);
        Assert.Empty(Routes.Rank(copy, [], [1], 5, 1000, true));
    }

    [Fact]
    public void SameSystemAndMinimumReturnFilterEligibleDestinations()
    {
        var market = Example();
        var routes = Routes.Rank(market, [], [1], 30, 10000, false, 50);
        Assert.Equal([3, 2], routes.Select(r => r.Destination.Id));
        Assert.Empty(Routes.Rank(market, [], [1], 30, 10000, true, 50.1m));
        Assert.Empty(Routes.Rank(market, [new(1, 1, "buy", 120, 110000)], [1], 30, 10000, true, 30));
        Assert.Empty(Routes.Rank(market, [], [], 30, 10000, false));
    }

    [Fact]
    public void LagrangePointsUseParentAndLocationMatchesIgnorePunctuation()
    {
        var terminals = Example().Terminals;
        Assert.Equal(terminals[0].GetOrbit(), terminals[1].GetOrbit());
        Assert.NotEqual(terminals[1].GetOrbit(), terminals[2].GetOrbit());
        Assert.Equal("[\"Stanton\",4]", terminals[0].GetOrbit().Key);
        Assert.True(terminals[0].Matches("Area18"));
        Assert.False(terminals[0].Matches("Area"));
        Assert.False(terminals[0].Matches(null));
    }

    [Fact]
    public void OnlyExplicitSelectionsStayPinnedAndSetTheImportTerminal()
    {
        var p = new Planner(new Settings());
        var m = Example();
        p.SetMarket(m);
        p.Detect(new("Area18"));
        Assert.Equal(1, p.Active?.Origin.Id);
        m.Prices[1] = m.Prices[1] with { PriceBuy = 80 };
        p.SetMarket(m);
        Assert.Equal(2, p.Active?.Origin.Id);
        p.SelectRoute(p.Ranked[1]);
        Assert.Equal(1, p.Origin?.Id);
        p.Detect(new("Area18", Balance: 5000));
        p.SetMarket(m);
        Assert.Equal(1, p.Active?.Origin.Id);
        p.Detect(new("Lorville"));
        Assert.Null(p.Active);
    }

    [Fact]
    public void ModeChangesPreserveManualSelectionAndSimpleUsesAllMatchingOrigins()
    {
        var s = new Settings { Origin = 1, FilterMode = "advanced", MinRoi = 40 };
        var p = new Planner(s);
        var m = Example();
        m.Prices[1] = m.Prices[1] with { PriceBuy = 80 };
        p.SetMarket(m);
        Assert.Equal(1, p.Origin?.Id);
        s.LocationMode = "auto";
        p.Detect(new("Area18"));
        Assert.Null(p.Origin);
        p.SelectTerminal(1);
        Assert.Equal(1, p.Active?.Origin.Id);
        s.FilterMode = "simple";
        p.Calculate();
        Assert.Equal(2, p.Active?.Origin.Id);
        Assert.Equal(2, p.Ranked.Length);
        p.Detect(new("Levski"));
        Assert.Empty(p.Ranked);
        s.FilterMode = "advanced";
        s.LocationMode = "manual";
        p.Calculate();
        Assert.Equal(1, p.Origin?.Id);
        p.SelectSystem("Pyro");
        Assert.Empty(s.Orbit);
        Assert.Equal(0, s.Origin);
        Assert.Empty(p.Ranked);
        p.SelectOrbit(m.Terminals[2].GetOrbit().Key);
        Assert.Equal(3, p.Origin?.Id);
    }
}
