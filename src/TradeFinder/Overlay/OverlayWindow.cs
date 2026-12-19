using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;

namespace TradeFinder;

internal sealed class OverlayWindow : Window
{
    internal static readonly Dictionary<string, string> Labels = new()
    {
        ["route"] = "Selected trade route",
        ["location"] = "Location & flight",
        ["cargo"] = "Cargo & budget",
        ["market"] = "Market status"
    };

    private readonly Canvas canvas = new() { Background = Brushes.Transparent };
    private readonly Dictionary<string, TextBlock> values = [];
    private OverlaySettings layout;
    private X11Overlay? x11;
    private WaylandOverlay? wayland;
    private readonly Action<string> notify;
    public bool NativeWayland { get; private set; }
    private bool visible = true;
    private bool clickThrough;

    public OverlayWindow(OverlaySettings settings, Action<string> notify)
    {
        this.notify = notify;
        layout = settings;
        clickThrough = settings.ClickThrough;
        Title = "SC Trade Finder Overlay";
        WindowDecorations = WindowDecorations.None;
        CanResize = ShowInTaskbar = ShowActivated = Focusable = false;
        Topmost = true;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Content = canvas;
        foreach (var (id, label) in Labels)
        {
            var text = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontSize = 14 };
            values[id] = text;
            var widget = new Border
            {
                Tag = id,
                Padding = new(16, 12),
                Width = 308,
                CornerRadius = new(10),
                Background = Brush.Parse("#13131F"),
                BorderThickness = new(1),
                BorderBrush = Brush.Parse("#554776"),
                Child = new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = label.ToUpperInvariant(), FontWeight = FontWeight.SemiBold,
                            FontSize = 11, Foreground = Brush.Parse("#BDA6FF"), LetterSpacing = 1 },
                        text
                    }
                }
            };
            widget.SizeChanged += (_, _) => Place(widget);
            canvas.Children.Add(widget);
        }
        canvas.SizeChanged += (_, _) => ArrangeWidgets();

        // Always allow recovery if another program owns the shortcut.
        DoubleTapped += (_, _) => { if (!clickThrough) ToggleInput(); };
    }

    public void Start(bool experimentalWayland)
    {
        if (!OperatingSystem.IsLinux()) return;
        // The Wayland preference can fall back to X11 at startup. Only pass an XID to Xlib.
        if (TryGetPlatformHandle() is { HandleDescriptor: "XID", Handle: not 0 } handle)
            x11 = new(handle.Handle, Toggle, ToggleInput);
        else if (experimentalWayland)
            NativeWayland = true;
        Screens.Changed += ScreensChanged;
        if (x11?.NeedsClipping == true)
        {
            foreach (var widget in canvas.Children.OfType<Border>()) widget.CornerRadius = new(0);
            x11.Clip([]);
            canvas.LayoutUpdated += (_, _) => x11?.Clip(canvas.Children
                .Where(c => c.IsVisible).Select(c => PixelRect.FromRect(c.Bounds, RenderScaling)).ToArray());
        }
        Display();
    }

    private void ScreensChanged(object? sender, EventArgs e) => Display();

    public void Stop()
    {
        Screens.Changed -= ScreensChanged;
        wayland?.Dispose();
        wayland = null;
        x11?.Dispose();
        x11 = null;
        Close();
    }

    public void Toggle() { visible = !visible; Display(); }
    public void ToggleInput() { clickThrough = !clickThrough; x11?.Input(clickThrough); }
    public void Apply(OverlaySettings settings)
    {
        layout = settings;
        visible = true;
        clickThrough = layout.ClickThrough;
        Display();
    }

    public static string ScreenId(Screen screen) => screen.DisplayName ?? screen.Bounds.ToString();

    private void Display()
    {
        var screen = Screens.All.FirstOrDefault(s => ScreenId(s) == layout.DisplayId) ?? Screens.Primary ?? Screens.All.FirstOrDefault();
        if (NativeWayland)
        {
            wayland?.Dispose();
            wayland = null;
            if (screen != null && visible && layout.Enabled && layout.Widgets.Values.Any(w => w.Enabled))
            {
                wayland = new(notify);
                wayland.Show(screen, canvas.Children, layout);
            }
            return;
        }
        if (screen == null || !visible || !layout.Enabled || x11 == null)
        {
            if (IsVisible) Hide();
            return;
        }
        var bounds = screen.Bounds;
        Width = bounds.Width / screen.Scaling;
        Height = bounds.Height / screen.Scaling;
        Position = bounds.Position;
        ArrangeWidgets();
        x11.Input(clickThrough);
        if (!IsVisible) Show();
        Position = bounds.Position;
        x11.Raise();
    }

    private void ArrangeWidgets()
    {
        foreach (var control in canvas.Children) Place(control);
    }

    private void Place(Control control)
    {
        var widget = layout.Widgets[(string)control.Tag!];
        control.IsVisible = widget.Enabled;
        control.Opacity = layout.Opacity / 100;
        var point = widget.Position(canvas.Bounds.Size, control.Bounds.Size);
        Canvas.SetLeft(control, point.X);
        Canvas.SetTop(control, point.Y);
    }

    public void Update(Planner planner, string source)
    {
        var s = planner.Settings;
        var telemetry = planner.Telemetry;
        values["route"].Text = planner.Active switch
        {
            { } route => $"{route.Commodity}  ·  {route.Volume}\n{route.Origin.Name} → {route.Destination.Name}\n{route.Earnings} aUEC · {route.ProviderName}",
            _ when !planner.BetweenTerminals => "Select a trade terminal to find a route.",
            _ when planner.Origin == null || planner.Destination == null || planner.Origin.Id == planner.Destination.Id
                => "Select two different trade terminals.",
            _ => "No profitable trades match this route and filters."
        };
        values["location"].Text = telemetry.Overlay;
        values["cargo"].Text = $"{s.Cargo:N0} SCU available\n{planner.Budget:N0} aUEC {(planner.LiveBudget ? "live balance" : "budget")}";
        values["market"].Text = planner.Book.FetchedAt is { } fetched
            ? $"{source} synced  ·  {Routes.Age(fetched)}\nVerify community prices in game."
            : $"Waiting for {source} prices";
        wayland?.Update();
    }
}
