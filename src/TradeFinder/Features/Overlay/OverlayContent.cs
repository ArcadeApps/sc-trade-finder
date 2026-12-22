using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

internal sealed class OverlayContent
{
    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>()
    {
        ["route"] = "Selected trade route",
        ["location"] = "Location & flight",
        ["cargo"] = "Cargo & budget",
        ["market"] = "Market status"
    };

    public IReadOnlyDictionary<string, OverlayWidget> Widgets { get; }
    public IEnumerable<OverlayWidget> Visible => Widgets.Values.Where(widget => widget.IsVisible);
    public OverlaySettings Layout { get; private set; }

    public OverlayContent(OverlaySettings settings)
    {
        Layout = settings;
        Widgets = Labels.ToDictionary(pair => pair.Key,
            pair => new OverlayWidget(pair.Key, pair.Value, settings.Widgets[pair.Key]));
        ApplyVisibility();
    }

    public void Apply(OverlaySettings settings)
    {
        Layout = settings;
        foreach (var (id, widget) in Widgets) widget.ApplySizes(settings.Widgets[id]);
        ApplyVisibility();
    }

    private void ApplyVisibility()
    {
        foreach (var (id, widget) in Widgets)
        {
            widget.IsVisible = Layout.Widgets[id].Enabled;
            widget.Opacity = Layout.Opacity / 100;
        }
    }

    public void Update(Planner planner, string source)
    {
        Widgets["route"].Text = planner.Active switch
        {
            { } route => $"{route.Commodity}  ·  {route.Volume}\n{route.Origin.Name} → {route.Destination.Name}\n{route.Earnings} aUEC · {route.ProviderName}",
            _ when !planner.BetweenTerminals => "Select a trade terminal to find a route.",
            _ when planner.Origin == null || planner.Destination == null || planner.Origin.Id == planner.Destination.Id
                => "Select two different trade terminals.",
            _ => "No profitable trades match this route and filters."
        };
        Widgets["location"].Text = planner.Telemetry.Overlay;
        Widgets["cargo"].Text = $"Capacity: {planner.Cargo:N0} SCU\n{(planner.LiveBudget ? "Balance" : "Budget")}: {planner.Budget:N0} aUEC";
        Widgets["market"].Text = planner.Book.FetchedAt is { } fetched
            ? $"{source} synced  ·  {Routes.Age(fetched)}\nVerify community prices in game."
            : $"Waiting for {source} prices";
    }
}
