using System.Text.Json.Serialization;

namespace TradeFinder;

public record Observation(int TerminalId, int CommodityId, string Side, decimal Price, long ObservedAt)
{
    [JsonIgnore] public (int, int, string) Key => (TerminalId, CommodityId, Side);
}

public record Route(Terminal Origin, Terminal Destination, int CommodityId, string Commodity,
    decimal Buy, decimal Sell, decimal Quantity, long BuyTime, long SellTime, bool Local, bool UnknownStock)
{
    public (int, int, int) Key => (Origin.Id, CommodityId, Destination.Id);
    public decimal Cost => Buy * Quantity;
    public decimal Profit => (Sell - Buy) * Quantity;
    public decimal Margin => (Sell - Buy) * 100 / Buy;
    public string ProviderId { get; init; } = "";
    public string ProviderName { get; init; } = "";
    public bool ShowOrigin { get; init; }
    public string DestinationLabel => (ShowOrigin ? $"{Origin.Name} → " : "") +
        $"{Destination.Name}  ·  {Destination.StarSystemName}" + (ProviderName.Length > 0 ? $"  ·  {ProviderName}" : "");
    public string Prices => $"{Buy:#,0.##}  /  {Sell:#,0.##}";
    public string Volume => $"{Quantity:N0} SCU";
    public string Earnings => $"+{Profit:#,0.##}";
    public string Return => $"{Margin:N1}% ROI";
}

public static class Routes
{
    public static Route[] Rank(Market market, IEnumerable<Observation> observations, IEnumerable<int> origins,
        decimal cargo, decimal budget, bool sameSystem, decimal minRoi = 0, IEnumerable<int>? destinations = null) =>
        OrderByProfit(Candidates(market, observations, origins, cargo, budget, sameSystem, minRoi, destinations));

    internal static Route[] OrderByProfit(IEnumerable<Route> routes) =>
        routes.OrderByDescending(r => r.Profit).ThenBy(r => r.Destination.Name).ToArray();

    private static IReadOnlyList<Price> Listings(Market market, IReadOnlyCollection<Observation> reports)
    {
        if (reports.Count == 0) return market.Prices;
        var prices = market.Prices.ToList();
        var pairs = prices.Select(p => (p.IdTerminal, p.IdCommodity)).ToHashSet();
        var names = market.Catalog();
        foreach (var o in reports)
        {
            if (pairs.Add((o.TerminalId, o.CommodityId)) && names.TryGetValue(o.CommodityId, out var name))
                prices.Add(new(o.TerminalId, o.CommodityId, name, 0, 0));
        }
        return prices;
    }

    internal static IEnumerable<Route> Candidates(Market market, IEnumerable<Observation> observations,
        IEnumerable<int> origins, decimal cargo, decimal budget, bool sameSystem, decimal minRoi, IEnumerable<int>? destinations)
    {
        var ids = origins.ToHashSet();
        if (ids.Count == 0 || cargo < 1 || budget <= 0 || minRoi < 0) yield break;

        var terminals = market.Terminals.Where(t => t.Available).ToDictionary(t => t.Id);
        var latest = observations.Where(o => o.Price > 0).GroupBy(o => o.Key)
            .ToDictionary(g => g.Key, g => g.MaxBy(o => o.ObservedAt)!);
        var prices = Listings(market, latest.Values);

        // Source timestamps use seconds. A tie belongs to the source, and overrides never change stock.
        Observation? Newer(Price p, string side) =>
            latest.TryGetValue((p.IdTerminal, p.IdCommodity, side), out var o) &&
            o.ObservedAt > p.DateModified * 1000 ? o : null;

        var targets = destinations?.ToHashSet();
        var byCommodity = prices.Where(p => targets == null || targets.Contains(p.IdTerminal))
            .ToLookup(p => p.IdCommodity);
        foreach (var source in prices.Where(p => ids.Contains(p.IdTerminal)))
        {
            if (!terminals.TryGetValue(source.IdTerminal, out var origin)) continue;
            var purchase = Newer(source, "buy");
            var buy = purchase?.Price ?? source.PriceBuy;
            if (buy <= 0) continue;
            var supply = Math.Min(cargo, budget / buy);
            if (source.ScuBuy is >= 0) supply = Math.Min(supply, source.ScuBuy.Value);
            if (supply < 1) continue;
            foreach (var target in byCommodity[source.IdCommodity])
            {
                if (target.IdTerminal == origin.Id || !terminals.TryGetValue(target.IdTerminal, out var destination) ||
                    sameSystem && origin.StarSystemName != destination.StarSystemName) continue;
                var sale = Newer(target, "sell");
                var sell = sale?.Price ?? target.PriceSell;
                if (sell <= buy || (sell - buy) * 100 / buy < minRoi) continue;
                var quantity = target.ScuSell is >= 0 ? Math.Min(supply, target.ScuSell.Value) : supply;
                if (quantity < 1) continue;
                yield return new(origin, destination, source.IdCommodity, source.CommodityName, buy, sell,
                    decimal.Floor(quantity), purchase?.ObservedAt ?? source.DateModified * 1000,
                    sale?.ObservedAt ?? target.DateModified * 1000, purchase != null || sale != null,
                    source.ScuBuy is null or < 0 || target.ScuSell is null or < 0) { ShowOrigin = ids.Count > 1 };
            }
        }
    }

    public static string Age(long time)
    {
        if (time <= 0) return "Unknown age";
        var minutes = (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - time) / 60000;
        return minutes switch
        {
            < 1 => "Just now",
            < 60 => $"{minutes}m ago",
            < 1440 => $"{minutes / 60}h ago",
            _ => $"{minutes / 1440}d ago"
        };
    }
}
