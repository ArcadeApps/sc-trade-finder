using Avalonia.Controls;
using Avalonia.Platform;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

internal sealed class OverlayWindow
{
    private readonly OverlayContent content;
    private readonly Action<string> notify;
    private Screens? screens;
    private WindowsOverlay? windows;
    private X11OverlayWindow? x11;
    private WaylandOverlay? wayland;
    private bool visible = true;
    private bool clickThrough;
    private bool settingsOpen;

    public bool NativeWayland { get; private set; }
    internal bool ShouldShow => visible && content.Layout.Enabled && content.Visible.Any();
    // The full-screen X11 input surface would otherwise block the settings dialog.
    private bool X11ClickThrough => settingsOpen || clickThrough;

    public OverlayWindow(OverlaySettings settings, Action<string> notify)
    {
        this.notify = notify;
        content = new(settings);
        clickThrough = settings.ClickThrough;
    }

    public void Start(Window main, bool experimentalWayland)
    {
        var handle = main.TryGetPlatformHandle();
        if (OperatingSystem.IsWindows() && handle is { HandleDescriptor: "HWND", Handle: not 0 })
            windows = new(main, handle.Handle, Toggle, ToggleInput, notify);
        else if (!OperatingSystem.IsLinux()) return;
        // The Wayland preference can fall back to X11 at startup. Only pass an XID to Xlib.
        else if (handle is { HandleDescriptor: "XID" })
            x11 = new(content, Toggle, ToggleInput);
        else if (experimentalWayland)
            NativeWayland = true;
        else return;

        screens = main.Screens;
        screens.Changed += ScreensChanged;
        Display();
    }

    private void ScreensChanged(object? sender, EventArgs e) => Display();

    public void Stop()
    {
        if (screens != null) screens.Changed -= ScreensChanged;
        screens = null;
        windows?.Dispose();
        windows = null;
        x11?.Dispose();
        x11 = null;
        wayland?.Dispose();
        wayland = null;
        NativeWayland = false;
    }

    public void Toggle() { visible = !visible; Display(); }

    public void ToggleInput()
    {
        clickThrough = !clickThrough;
        if (windows != null) Display();
        else x11?.SetClickThrough(X11ClickThrough);
    }

    public void SetSettingsOpen(bool open)
    {
        settingsOpen = open;
        x11?.SetClickThrough(X11ClickThrough);
    }

    public void Apply(OverlaySettings settings)
    {
        content.Apply(settings);
        visible = true;
        clickThrough = settings.ClickThrough;
        Display();
    }

    public void Update(Planner planner, string source)
    {
        content.Update(planner, source);
        windows?.Update();
        wayland?.Update();
    }

    public static string ScreenId(Screen screen) => screen.DisplayName ?? screen.Bounds.ToString();

    private void Display()
    {
        if (screens == null) return;
        var screen = screens.All.FirstOrDefault(s => ScreenId(s) == content.Layout.DisplayId)
            ?? screens.Primary ?? screens.All.FirstOrDefault();

        // Wayland layers are tied to the output and recreated on each display change.
        wayland?.Dispose();
        wayland = null;
        if (screen == null || !ShouldShow)
        {
            windows?.Hide();
            x11?.Hide();
            return;
        }

        if (windows != null) windows.Show(screen, content.Visible, content.Layout, clickThrough);
        else if (x11 != null) x11.Show(screen, X11ClickThrough);
        else if (NativeWayland)
        {
            wayland = new(notify, screen, content.Layout);
            wayland.Show(content.Visible);
        }
    }
}
