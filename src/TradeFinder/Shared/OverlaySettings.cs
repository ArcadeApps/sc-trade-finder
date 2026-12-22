using Avalonia;

namespace TradeFinder.Shared;

public record FreeMargin(double Pixels, bool FromEnd);

public enum StackDirection { Down, Up, Right, Left }

public record AnchorStack(StackDirection Direction, double Gap = 8);

public record Widget(bool Enabled, string Anchor, double MarginX = 24, double MarginY = 24,
    double TitleScale = 100, double TextScale = 100)
{
    public const string Free = "Free";
    public double? X { get; init; }
    public double? Y { get; init; }
    public FreeMargin? Horizontal { get; init; }
    public FreeMargin? Vertical { get; init; }
    public bool AllowOverlap { get; init; }
    public static readonly string[] Anchors = ["TopLeft", "TopCenter", "TopRight", "CenterLeft",
        "Center", "CenterRight", "BottomLeft", "BottomCenter", "BottomRight"];

    public Widget Normalize(string fallback)
    {
        static string Edge(double n, string near, string far) => n <= 25 ? near : n >= 75 ? far : "Center";
        var anchor = Anchor;
        // Older settings used X/Y without an anchor. Only an explicit Free opts in.
        if (anchor != Free && !Anchors.Contains(anchor))
        {
            anchor = X.HasValue && Y.HasValue
                ? Edge(Y.Value, "Top", "Bottom") + Edge(X.Value, "Left", "Right") : fallback;
            if (anchor == "CenterCenter") anchor = "Center";
        }
        var x = Math.Clamp(MarginX, anchor.EndsWith("Left") || anchor.EndsWith("Right") ? 0 : -10000, 10000);
        var y = Math.Clamp(MarginY, anchor.StartsWith("Top") || anchor.StartsWith("Bottom") ? 0 : -10000, 10000);
        var widget = new Widget(Enabled, anchor, x, y, Settings.NormalizeScale(TitleScale), Settings.NormalizeScale(TextScale));
        if (anchor != Free) return widget;
        return widget with
        {
            X = Horizontal == null ? Math.Clamp(X ?? 50, 0, 100) : null,
            Y = Vertical == null ? Math.Clamp(Y ?? 50, 0, 100) : null,
            Horizontal = Horizontal,
            Vertical = Vertical,
            AllowOverlap = AllowOverlap
        };
    }

    // Percentages span the available travel so both ends stay flush with the screen.
    public Widget MoveTo(Point position, Size screen, Size widget)
    {
        static double Percent(double value, double space) =>
            space > 0 ? Math.Clamp(value / space, 0, 1) * 100 : 0;
        return this with
        {
            Anchor = Free,
            AllowOverlap = false,
            Horizontal = null,
            Vertical = null,
            X = Percent(position.X, screen.Width - widget.Width),
            Y = Percent(position.Y, screen.Height - widget.Height)
        };
    }

    public Point Position(Size screen, Size widget)
    {
        static double FreeAxis(double space, double? percent, FreeMargin? margin)
        {
            if (space <= 0) return 0;
            if (margin == null) return space * (percent ?? 50) / 100;
            return Math.Clamp(margin.FromEnd ? space - margin.Pixels : margin.Pixels, 0, space);
        }
        if (Anchor == Free)
            return new(FreeAxis(screen.Width - widget.Width, X, Horizontal),
                FreeAxis(screen.Height - widget.Height, Y, Vertical));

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
    public bool AvoidOverlap { get; set; } = true;
    public Dictionary<string, AnchorStack> AnchorStacks { get; set; } = [];
    public string[] FreeOrder { get; set; } = [];
    public Dictionary<string, Widget> Widgets { get; set; } = new()
    {
        ["route"] = new(true, "TopLeft"),
        ["location"] = new(true, "BottomLeft"),
        ["cargo"] = new(false, "TopRight"),
        ["market"] = new(false, "BottomRight")
    };

    public AnchorStack StackFor(string anchor)
    {
        var stack = AnchorStacks?.GetValueOrDefault(anchor);
        if (stack == null || !Enum.IsDefined(stack.Direction))
            return new(anchor.StartsWith("Bottom") ? StackDirection.Up : StackDirection.Down);
        return stack with { Gap = Math.Clamp(stack.Gap, 0, 100) };
    }

    public OverlaySettings Normalize()
    {
        var defaults = new OverlaySettings();
        foreach (var (key, fallback) in defaults.Widgets)
            defaults.Widgets[key] = Widgets?.GetValueOrDefault(key)?.Normalize(fallback.Anchor) ?? fallback;
        var order = (FreeOrder ?? []).Where(id => id != null && defaults.Widgets.ContainsKey(id)).Distinct().ToArray();
        var stacks = Widget.Anchors.Where(a => AnchorStacks?.ContainsKey(a) == true).ToDictionary(a => a, StackFor);
        return this with { Opacity = Math.Clamp(Opacity, 20, 100), Widgets = defaults.Widgets,
            AnchorStacks = stacks, FreeOrder = order };
    }

    public void PlaceLast(string id) => FreeOrder = [.. FreeOrder.Where(key => key != id), id];
}
