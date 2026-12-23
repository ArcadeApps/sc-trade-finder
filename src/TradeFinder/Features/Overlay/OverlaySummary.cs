using TradeFinder.Features.RoutePlanning;

namespace TradeFinder.Features.Overlay;

internal sealed record OverlaySummary(string Route, string Location, string Cargo, string Market)
{
    public static OverlaySummary From(Planner planner, string source)
    {
        var trade = planner.Active switch
        {
            { } route => $"{route.Commodity}  ·  {route.Volume}\n{route.Origin.Name} → {route.Destination.Name}\n{route.Earnings} aUEC · {route.ProviderName}",
            _ when !planner.BetweenTerminals => "Select a trade terminal to find a route.",
            _ when planner.Origin == null || planner.Destination == null || planner.Origin.Id == planner.Destination.Id
                => "Select two different trade terminals.",
            _ => "No profitable trades match this route and filters."
        };
        var cargo = $"Capacity: {planner.Cargo:N0} SCU\n{(planner.LiveBudget ? "Balance" : "Budget")}: {planner.Budget:N0} aUEC";
        var market = planner.Book.FetchedAt is { } fetched
            ? $"{source} synced  ·  {Routes.Age(fetched)}\nVerify community prices in game."
            : $"Waiting for {source} prices";
        return new(trade, planner.Telemetry.Overlay, cargo, market);
    }
}
