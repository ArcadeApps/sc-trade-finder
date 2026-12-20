using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

internal sealed class OverlayWindow
{
    internal const double WidgetWidth = 308;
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
    private Screens? screens;
    private Window? window;
    private WindowsOverlay? windows;
    private X11Overlay? x11;
    private WaylandOverlay? wayland;
    private readonly Action<string> notify;
    public bool NativeWayland { get; private set; }
    private bool visible = true;
    private bool clickThrough;
    private bool settingsOpen;
    internal bool ShouldShow => visible && layout.Enabled && layout.Widgets.Values.Any(w => w.Enabled);

    public OverlayWindow(OverlaySettings settings, Action<string> notify)
    {
        this.notify = notify;
        layout = settings;
        clickThrough = settings.ClickThrough;
        foreach (var id in Labels.Keys)
        {
            var text = new TextBlock();
            values[id] = text;
            var widget = CreateWidget(id, text, key => (IBrush)Application.Current!.Resources[key]!);
            widget.SizeChanged += (_, _) => { if (x11 != null) ArrangeWidgets(); };
            canvas.Children.Add(widget);
        }
        canvas.SizeChanged += (_, _) => ArrangeWidgets();

        // Always allow recovery if another program owns the shortcut.
        canvas.DoubleTapped += (_, _) => { if (!clickThrough) ToggleInput(); };
    }

    internal static Border CreateWidget(string id, TextBlock text, Func<string, IBrush> brush)
    {
        text.TextWrapping = TextWrapping.Wrap;
        text.Foreground = brush("OverlayText");
        text.FontSize = 14;
        return new Border
        {
            Tag = id,
            Padding = new(16, 12),
            Width = WidgetWidth,
            CornerRadius = new(10),
            Background = brush("OverlayBackground"),
            BorderThickness = new(1),
            BorderBrush = brush("OverlayBorder"),
            Child = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = Labels[id].ToUpperInvariant(), FontWeight = FontWeight.SemiBold,
                        FontSize = 11, Foreground = brush("OverlayTitle"), LetterSpacing = 1 },
                    text
                }
            }
        };
    }

    public void Start(Window main, bool experimentalWayland)
    {
        var handle = main.TryGetPlatformHandle();
        if (OperatingSystem.IsWindows() && handle is { HandleDescriptor: "HWND", Handle: not 0 })
            windows = new(main, handle.Handle, Toggle, ToggleInput, notify);
        else if (!OperatingSystem.IsLinux()) return;
        // The Wayland preference can fall back to X11 at startup. Only pass an XID to Xlib.
        else if (handle is { HandleDescriptor: "XID" })
            x11 = new(Toggle, ToggleInput);
        else if (experimentalWayland)
            NativeWayland = true;
        screens = main.Screens;
        screens.Changed += ScreensChanged;
        if (x11?.NeedsClipping == true)
        {
            foreach (var widget in canvas.Children.OfType<Border>()) widget.CornerRadius = new(0);
            canvas.LayoutUpdated += ClipWidgets;
        }
        Display();
    }

    private void ScreensChanged(object? sender, EventArgs e) => Display();

    public void Stop()
    {
        if (screens != null) screens.Changed -= ScreensChanged;
        screens = null;
        canvas.LayoutUpdated -= ClipWidgets;
        CloseWindow();
        windows?.Dispose();
        windows = null;
        x11?.Dispose();
        x11 = null;
    }

    public void Toggle() { visible = !visible; Display(); }

    public void ToggleInput()
    {
        clickThrough = !clickThrough;
        if (windows != null) Display();
        else UpdateX11Input();
    }

    public void SetSettingsOpen(bool open)
    {
        settingsOpen = open;
        UpdateX11Input();
    }

    private void UpdateX11Input()
    {
        // The full-screen X11 input surface would otherwise block the settings dialog.
        if (window != null) x11?.Input(settingsOpen || clickThrough);
    }

    public void Apply(OverlaySettings settings)
    {
        layout = settings;
        visible = true;
        clickThrough = layout.ClickThrough;
        Display();
    }

    public static string ScreenId(Screen screen) => screen.DisplayName ?? screen.Bounds.ToString();

    private void CloseWindow()
    {
        windows?.Hide();
        wayland?.Dispose();
        wayland = null;
        if (window == null) return;
        // Keep the live widgets for the next window, but release the native surface.
        window.Content = null;
        window.Close();
        window = null;
    }

    private void ClipWidgets(object? sender, EventArgs e)
    {
        if (window == null) return;
        x11?.Clip(canvas.Children.Where(c => c.IsVisible)
            .Select(c => PixelRect.FromRect(c.Bounds, window.RenderScaling)).ToArray());
    }

    private void Display()
    {
        if (screens == null) return;
        var screen = screens.All.FirstOrDefault(s => ScreenId(s) == layout.DisplayId)
            ?? screens.Primary ?? screens.All.FirstOrDefault();
        if (screen == null || !ShouldShow)
        {
            CloseWindow();
            return;
        }
        if (windows != null)
        {
            windows.Show(screen, canvas.Children, layout, clickThrough);
            return;
        }
        if (NativeWayland)
        {
            wayland?.Dispose();
            wayland = new(notify, screen, layout);
            wayland.Show(canvas.Children);
            return;
        }
        if (x11 == null) return;
        if (window == null)
        {
            window = new Window
            {
                Title = "SC Trade Finder Overlay",
                WindowDecorations = WindowDecorations.None,
                CanResize = false,
                ShowInTaskbar = false,
                ShowActivated = false,
                Focusable = false,
                Topmost = true,
                Background = Brushes.Transparent,
                TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
                Content = canvas
            };
            if (window.TryGetPlatformHandle() is not { HandleDescriptor: "XID", Handle: not 0 } handle)
            {
                CloseWindow();
                return;
            }
            x11.Attach(handle.Handle);
        }
        var bounds = screen.Bounds;
        window.Width = bounds.Width / screen.Scaling;
        window.Height = bounds.Height / screen.Scaling;
        window.Position = bounds.Position;
        ArrangeWidgets();
        UpdateX11Input();
        if (!window.IsVisible) window.Show();
        window.Position = bounds.Position;
        x11.Raise();
    }

    // Off-screen widgets have no layout manager to propagate a changed text height
    // through the stack to the border. Remeasure both before sizing the native surface.
    internal static PixelSize LayoutWidget(Control control, double scale)
    {
        if (control is Border { Child: { } content }) content.InvalidateMeasure();
        control.InvalidateMeasure();
        control.Measure(Size.Infinity);
        var size = PixelSize.FromSize(control.DesiredSize, scale);
        control.Arrange(new Rect(size.ToSize(scale)));
        return size;
    }

    internal static Dictionary<Control, (PixelSize Size, Point Position)> LayoutWidgets(
        IEnumerable<Control> controls, double scale, Size screen, OverlaySettings layout)
    {
        var pixels = controls.ToDictionary(c => c, c => LayoutWidget(c, scale));
        var sizes = pixels.Keys.ToDictionary(c => (string)c.Tag!, c => c.Bounds.Size);
        var placed = OverlayLayout.Arrange(layout, screen, sizes);
        return pixels.ToDictionary(p => p.Key, p => (p.Value, placed[(string)p.Key.Tag!].Position));
    }

    private void ArrangeWidgets()
    {
        var sizes = canvas.Children.ToDictionary(c => (string)c.Tag!, c => c.Bounds.Size);
        var placed = OverlayLayout.Arrange(layout, canvas.Bounds.Size, sizes);
        foreach (var control in canvas.Children)
        {
            control.IsVisible = placed.TryGetValue((string)control.Tag!, out var rect);
            control.Opacity = layout.Opacity / 100;
            Canvas.SetLeft(control, rect.X);
            Canvas.SetTop(control, rect.Y);
        }
    }

    public void Update(Planner planner, string source)
    {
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
        values["cargo"].Text = $"{planner.Cargo:N0} SCU capacity\n{planner.Budget:N0} aUEC {(planner.LiveBudget ? "live balance" : "budget")}";
        values["market"].Text = planner.Book.FetchedAt is { } fetched
            ? $"{source} synced  ·  {Routes.Age(fetched)}\nVerify community prices in game."
            : $"Waiting for {source} prices";
        windows?.Update();
        wayland?.Update();
    }
}
