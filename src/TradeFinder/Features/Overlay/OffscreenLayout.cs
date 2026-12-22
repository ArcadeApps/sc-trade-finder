using Avalonia;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

internal static class OffscreenLayout
{
    // Off-screen controls have no layout manager to propagate a changed text height
    // through the stack to the border. Remeasure both before sizing the native surface.
    public static Size Measure(OverlayWidget widget)
    {
        widget.Child?.InvalidateMeasure();
        widget.InvalidateMeasure();
        widget.Measure(Size.Infinity);
        return widget.DesiredSize;
    }

    public static PixelSize Arrange(OverlayWidget widget, double scale)
    {
        var size = PixelSize.FromSize(Measure(widget), scale);
        widget.Arrange(new Rect(size.ToSize(scale)));
        return size;
    }

    public static Dictionary<OverlayWidget, (PixelSize Size, Point Position)> Arrange(
        IEnumerable<OverlayWidget> widgets, double scale, Size screen, OverlaySettings layout)
    {
        var pixels = widgets.ToDictionary(widget => widget, widget => Arrange(widget, scale));
        var sizes = pixels.Keys.ToDictionary(widget => widget.Id, widget => widget.Bounds.Size);
        var placed = OverlayLayout.Arrange(layout, screen, sizes);
        return pixels.ToDictionary(p => p.Key, p => (p.Value, placed[p.Key.Id].Position));
    }
}
