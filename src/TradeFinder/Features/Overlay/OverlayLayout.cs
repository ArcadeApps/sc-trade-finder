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
            StackAnchored(group, widgets, screen, preferred, placed);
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

    private static void StackAnchored(IGrouping<string, string> group, Dictionary<string, Widget> widgets,
        Size screen, Dictionary<string, Rect> preferred, Dictionary<string, Rect> placed)
    {
        // Only join stacks that collide. A newly centered stack may reach another one.
        var stacks = group.Select(id => new List<string> { id }).ToList();
        while (stacks.Count > 1)
        {
            var pair = (from a in stacks from b in stacks
                        where a != b && a.Any(i => b.Any(j => TooClose(placed[i], placed[j])))
                        select (a, b)).FirstOrDefault();
            if (pair.a == null) break;
            pair.a.AddRange(pair.b);
            stacks.Remove(pair.b);

            // Use the original widget order to break ties between identical margins.
            var members = group.Where(pair.a.Contains).OrderBy(id => widgets[id].MarginY).ToArray();
            var height = members.Sum(id => preferred[id].Height + Gap) - Gap;
            var bottom = group.Key.StartsWith("Bottom");
            var top = bottom ? preferred[members[0]].Bottom - height
                : group.Key.StartsWith("Top") ? preferred[members[0]].Top
                : members.Average(id => preferred[id].Center.Y) - height / 2;
            top = Math.Clamp(top, 0, Math.Max(0, screen.Height - height));
            foreach (var id in bottom ? members.Reverse() : members)
            {
                var rect = preferred[id];
                var y = Math.Min(top, Math.Max(0, screen.Height - rect.Height));
                placed[id] = new Rect(rect.X, y, rect.Width, rect.Height);
                top += rect.Height + Gap;
            }
        }
    }

    private static bool TooClose(Rect a, Rect b) =>
        a.Right + Gap > b.Left + Tolerance && b.Right + Gap > a.Left + Tolerance &&
        a.Bottom + Gap > b.Top + Tolerance && b.Bottom + Gap > a.Top + Tolerance;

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
