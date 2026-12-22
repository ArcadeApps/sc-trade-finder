using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;

namespace TradeFinder.Features.Overlay;

// X11 uses one transparent window. Keep the shortcut connection alive while it is hidden.
internal sealed class X11OverlayWindow : IDisposable
{
    private readonly OverlayContent content;
    private readonly X11Overlay x11;
    private readonly Canvas canvas = new() { Background = Brushes.Transparent };
    private Window? window;
    private bool clickThrough;

    public X11OverlayWindow(OverlayContent content, Action toggle, Action toggleInput)
    {
        this.content = content;
        x11 = new(toggle, toggleInput);
        foreach (var widget in content.Widgets.Values)
        {
            if (x11.NeedsClipping) widget.CornerRadius = new(0);
            widget.SizeChanged += SizeChanged;
            canvas.Children.Add(widget);
        }
        canvas.SizeChanged += SizeChanged;
        if (x11.NeedsClipping) canvas.LayoutUpdated += ClipWidgets;
        // Allow recovery if another program owns the shortcut.
        canvas.DoubleTapped += (_, _) => { if (!clickThrough) toggleInput(); };
    }

    public void Show(Screen screen, bool passThrough)
    {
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
                Hide();
                return;
            }
            x11.Attach(handle.Handle);
        }
        var bounds = screen.Bounds;
        window.Width = bounds.Width / screen.Scaling;
        window.Height = bounds.Height / screen.Scaling;
        window.Position = bounds.Position;
        ArrangeWidgets();
        SetClickThrough(passThrough);
        if (!window.IsVisible) window.Show();
        window.Position = bounds.Position;
        x11.Raise();
    }

    public void SetClickThrough(bool enabled)
    {
        clickThrough = enabled;
        if (window != null) x11.Input(enabled);
    }

    private void SizeChanged(object? sender, SizeChangedEventArgs e) => ArrangeWidgets();

    private void ArrangeWidgets()
    {
        var sizes = content.Visible.ToDictionary(widget => widget.Id, widget => widget.Bounds.Size);
        var placed = OverlayLayout.Arrange(content.Layout, canvas.Bounds.Size, sizes);
        foreach (var (id, rect) in placed)
        {
            var widget = content.Widgets[id];
            Canvas.SetLeft(widget, rect.X);
            Canvas.SetTop(widget, rect.Y);
        }
    }

    private void ClipWidgets(object? sender, EventArgs e)
    {
        if (window == null) return;
        x11.Clip(content.Visible.Select(widget => PixelRect.FromRect(widget.Bounds, window.RenderScaling)).ToArray());
    }

    public void Hide()
    {
        if (window == null) return;
        window.Content = null;
        window.Close();
        window = null;
    }

    public void Dispose()
    {
        canvas.LayoutUpdated -= ClipWidgets;
        canvas.SizeChanged -= SizeChanged;
        foreach (var widget in content.Widgets.Values) widget.SizeChanged -= SizeChanged;
        Hide();
        canvas.Children.Clear();
        x11.Dispose();
    }
}
