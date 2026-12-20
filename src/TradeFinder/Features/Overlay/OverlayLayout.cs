using Avalonia;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

internal static class OverlayLayout
{
    private const double Gap = 8;
    // Fractional display scaling can put a computed edge just inside the gap.
    private const double Tolerance = 0.000001;

    public static Dictionary<string, Rect> Arrange(OverlaySettings settings, Size screen,
        IReadOnlyDictionary<string, Size> sizes, string? dragging = null)
    {
        var visible = settings.Widgets.Where(p => p.Value.Enabled && sizes.ContainsKey(p.Key));
        var preferred = visible.ToDictionary(p => p.Key, p =>
            new Rect(p.Value.Position(screen, sizes[p.Key]), sizes[p.Key]));
        if (!settings.AvoidOverlap) return preferred;

        var placed = new Dictionary<string, Rect>();
        var widgets = settings.Widgets;
        foreach (var group in preferred.Keys.Where(id => widgets[id].Anchor != Widget.Free)
                     .GroupBy(id => widgets[id].Anchor))
        {
            foreach (var id in group) placed[id] = preferred[id];
            if (group.Count() > 1) StackAnchored(group, settings, screen, preferred, placed);
        }

        // Unedited free widgets have priority over more recently positioned ones.
        foreach (var id in preferred.Keys.Where(id => widgets[id].Anchor == Widget.Free)
                     .OrderBy(id => id == dragging ? int.MaxValue : Array.IndexOf(settings.FreeOrder, id)))
        {
            var rect = preferred[id];
            placed[id] = id == dragging || widgets[id].AllowOverlap
                ? rect : Nearest(rect, screen, placed.Values);
        }
        return placed;
    }

    private static void StackAnchored(IGrouping<string, string> group, OverlaySettings settings,
        Size screen, Dictionary<string, Rect> preferred, Dictionary<string, Rect> placed)
    {
        var stack = settings.StackFor(group.Key);
        // Only join stacks that collide. A newly centered stack may reach another one.
        var stacks = group.Select(id => new List<string> { id }).ToList();
        while (stacks.Count > 1)
        {
            var pair = (from a in stacks from b in stacks
                        where a != b && a.Any(i => b.Any(j => TooClose(placed[i], placed[j], stack.Gap)))
                        select (a, b)).FirstOrDefault();
            if (pair.a == null) break;
            pair.a.AddRange(pair.b);
            stacks.Remove(pair.b);

            var direction = stack.Direction;
            var horizontal = direction is StackDirection.Right or StackDirection.Left;
            var spacing = (pair.a.Count - 1) * stack.Gap;
            var width = pair.a.Sum(id => preferred[id].Width) + spacing;
            var height = pair.a.Sum(id => preferred[id].Height) + spacing;
            // A smaller monitor may only have room along the other axis.
            if (horizontal && width > screen.Width && height <= screen.Height)
                direction = group.Key.StartsWith("Bottom") ? StackDirection.Up : StackDirection.Down;
            else if (!horizontal && height > screen.Height && width <= screen.Width)
                direction = group.Key.EndsWith("Right") ? StackDirection.Left : StackDirection.Right;

            horizontal = direction is StackDirection.Right or StackDirection.Left;
            var length = horizontal ? width : height;
            var space = horizontal ? screen.Width : screen.Height;
            var near = horizontal ? group.Key.EndsWith("Left") : group.Key.StartsWith("Top");
            var far = horizontal ? group.Key.EndsWith("Right") : group.Key.StartsWith("Bottom");
            // Keep the entire stack aligned to the anchor, even when the order is reversed.
            var members = group.Where(pair.a.Contains).OrderBy(id =>
                horizontal ? settings.Widgets[id].MarginX : settings.Widgets[id].MarginY).ToArray();
            var first = preferred[members[0]];
            var start = near ? (horizontal ? first.Left : first.Top)
                : far ? (horizontal ? first.Right : first.Bottom) - length
                : members.Average(id => horizontal ? preferred[id].Center.X : preferred[id].Center.Y) - length / 2;
            start = Math.Clamp(start, 0, Math.Max(0, space - length));
            if (direction is StackDirection.Up or StackDirection.Left) Array.Reverse(members);
            foreach (var id in members)
            {
                var rect = preferred[id];
                var extent = horizontal ? rect.Width : rect.Height;
                var offset = Math.Min(start, Math.Max(0, space - extent));
                placed[id] = new Rect(horizontal ? new Point(offset, rect.Y) : new Point(rect.X, offset), rect.Size);
                start += extent + stack.Gap;
            }
        }
    }

    private static bool TooClose(Rect a, Rect b, double gap = Gap) =>
        a.Right + gap > b.Left + Tolerance && b.Right + gap > a.Left + Tolerance &&
        a.Bottom + gap > b.Top + Tolerance && b.Bottom + gap > a.Top + Tolerance;

    private static Rect Nearest(Rect target, Size screen, ICollection<Rect> occupied)
    {
        if (!occupied.Any(r => TooClose(target, r))) return target;

        // A nearest feasible position keeps each coordinate or touches an obstacle's
        // padded edge. Combining both axes also finds gaps between multiple widgets.
        var xs = new List<double> { target.X };
        var ys = new List<double> { target.Y };
        foreach (var r in occupied)
        {
            xs.Add(r.Left - Gap - target.Width);
            xs.Add(r.Right + Gap);
            ys.Add(r.Top - Gap - target.Height);
            ys.Add(r.Bottom + Gap);
        }
        var best = target;
        var distance = double.PositiveInfinity;
        foreach (var x in xs)
        foreach (var y in ys)
        {
            var candidate = new Rect(x, y, target.Width, target.Height);
            if (x < 0 || y < 0 || candidate.Right > screen.Width + Tolerance ||
                candidate.Bottom > screen.Height + Tolerance ||
                occupied.Any(r => TooClose(candidate, r))) continue;
            var d = (x - target.X) * (x - target.X) + (y - target.Y) * (y - target.Y);
            if (d >= distance) continue;
            distance = d;
            best = candidate;
        }
        return best;
    }
}
