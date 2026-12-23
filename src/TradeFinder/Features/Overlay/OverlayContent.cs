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

    public void Update(OverlaySummary summary)
    {
        Widgets["route"].Text = summary.Route;
        Widgets["location"].Text = summary.Location;
        Widgets["cargo"].Text = summary.Cargo;
        Widgets["market"].Text = summary.Market;
    }
}
