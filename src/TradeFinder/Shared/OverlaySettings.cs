using Avalonia;

namespace TradeFinder.Shared;

public record Widget(bool Enabled, string Anchor, double MarginX = 24, double MarginY = 24)
{
    public double? X { get; init; }
    public double? Y { get; init; }
    public static readonly string[] Anchors = ["TopLeft", "TopCenter", "TopRight", "CenterLeft",
        "Center", "CenterRight", "BottomLeft", "BottomCenter", "BottomRight"];

    public Widget Normalize(string fallback)
    {
        static string Edge(double n, string near, string far) => n <= 25 ? near : n >= 75 ? far : "Center";
        var anchor = Anchor;
        if (!Anchors.Contains(anchor))
        {
            anchor = X.HasValue && Y.HasValue
                ? Edge(Y.Value, "Top", "Bottom") + Edge(X.Value, "Left", "Right") : fallback;
            if (anchor == "CenterCenter") anchor = "Center";
        }
        var x = Math.Clamp(MarginX, anchor.EndsWith("Left") || anchor.EndsWith("Right") ? 0 : -10000, 10000);
        var y = Math.Clamp(MarginY, anchor.StartsWith("Top") || anchor.StartsWith("Bottom") ? 0 : -10000, 10000);
        return new(Enabled, anchor, x, y);
    }

    public Point Position(Size screen, Size widget)
    {
        static double Axis(double space, double margin, bool near, bool far) =>
            Math.Clamp(near ? margin : far ? space - margin : space / 2 + margin, 0, Math.Max(0, space));
        return new(Axis(screen.Width - widget.Width, MarginX, Anchor.EndsWith("Left"), Anchor.EndsWith("Right")),
            Axis(screen.Height - widget.Height, MarginY, Anchor.StartsWith("Top"), Anchor.StartsWith("Bottom")));
    }
}

public record OverlaySettings
{
    public bool Enabled { get; set; } = true;
    public string DisplayId { get; set; } = "primary";
    public double Opacity { get; set; } = 90;
    public bool ClickThrough { get; set; } = true;
    public Dictionary<string, Widget> Widgets { get; set; } = new()
    {
        ["route"] = new(true, "TopLeft"),
        ["location"] = new(true, "BottomLeft"),
        ["cargo"] = new(false, "TopRight"),
        ["market"] = new(false, "BottomRight")
    };

    public OverlaySettings Normalize()
    {
        var defaults = new OverlaySettings();
        foreach (var (key, fallback) in defaults.Widgets)
            defaults.Widgets[key] = Widgets?.GetValueOrDefault(key)?.Normalize(fallback.Anchor) ?? fallback;
        return this with { Opacity = Math.Clamp(Opacity, 20, 100), Widgets = defaults.Widgets };
    }
}
