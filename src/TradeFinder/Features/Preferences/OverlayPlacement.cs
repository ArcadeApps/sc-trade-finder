using Avalonia;
using TradeFinder.Features.Overlay;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

// Work in display coordinates. The view converts pointer positions and measures the samples.
internal sealed class OverlayPlacement(OverlaySettings draft)
{
    public Dictionary<string, Size> TileSizes { get; } = [];

    public void SetAnchor(string id, string anchor, Point position, Size screen)
    {
        if (anchor == Widget.Free)
        {
            draft.PlaceLast(id);
            Move(id, position, screen);
        }
        else draft.Widgets[id] = (draft.Widgets[id] with { Anchor = anchor }).Normalize(anchor);
    }

    public void SetMargin(string id, bool horizontal, FreeMargin edge)
    {
        var widget = draft.Widgets[id];
        if (widget.Anchor != Widget.Free) return;
        draft.Widgets[id] = horizontal
            ? widget with { X = null, Horizontal = edge, AllowOverlap = false }
            : widget with { Y = null, Vertical = edge, AllowOverlap = false };
        draft.PlaceLast(id);
    }

    public void SetOffset(string id, bool horizontal, double value)
    {
        var widget = draft.Widgets[id];
        if (widget.Anchor == Widget.Free)
        {
            draft.PlaceLast(id);
            draft.Widgets[id] = horizontal
                ? widget with { X = value, Horizontal = null, AllowOverlap = false }
                : widget with { Y = value, Vertical = null, AllowOverlap = false };
        }
        else
        {
            draft.Widgets[id] = horizontal
                ? widget with { MarginX = value }
                : widget with { MarginY = value };
        }
    }

    public void Move(string id, Point position, Size screen) =>
        draft.Widgets[id] = draft.Widgets[id].MoveTo(position, screen, TileSizes[id]);

    public void Drop(string id, Size screen, bool overlap)
    {
        if (!draft.AvoidOverlap) return;
        var widget = draft.Widgets[id];
        if (overlap) draft.Widgets[id] = widget with { AllowOverlap = true };
        else if (widget.Enabled)
        {
            // Commit the preview's snap even if the live widget later has shorter text.
            var placed = OverlayLayout.Arrange(draft, screen, TileSizes);
            Move(id, placed[id].Position, screen);
        }
    }

    public (Dictionary<string, Rect> Placed, HashSet<string> Conflicts) Arrange(Size screen, string? moving)
    {
        var placed = OverlayLayout.Arrange(draft, screen, TileSizes, moving);
        var conflicts = new HashSet<string>();
        if (draft.AvoidOverlap)
        {
            foreach (var (id, rect) in placed)
            foreach (var (other, bounds) in placed)
            {
                if (id == other || !rect.Intersects(bounds)) continue;
                if (id != moving && other != moving &&
                    (draft.Widgets[id].AllowOverlap || draft.Widgets[other].AllowOverlap)) continue;
                conflicts.Add(id);
            }
        }
        return (placed, conflicts);
    }
}
