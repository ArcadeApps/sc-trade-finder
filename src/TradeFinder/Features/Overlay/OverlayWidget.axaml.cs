using Avalonia.Controls;
using Avalonia.Media;
using Lucide.Avalonia;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

internal sealed partial class OverlayWidget : Border
{
    public string Id { get; }
    public string? Text { get => Body.Text; set => Body.Text = value; }

    public OverlayWidget(string id, string label, Widget settings, IReadOnlyDictionary<string, IBrush>? brushes = null)
    {
        // Off-screen widgets need their brushes resolved before they join a visual tree.
        if (brushes != null)
            foreach (var (key, brush) in brushes) Resources[key] = brush;
        InitializeComponent();
        Id = id;
        TitleIcon.Kind = id switch
        {
            "route" => LucideIconKind.Route,
            "location" => LucideIconKind.MapPin,
            "cargo" => LucideIconKind.Package,
            "market" => LucideIconKind.ChartNoAxesCombined,
            _ => null
        };
        Title.Text = label.ToUpperInvariant();
        ApplySizes(settings);
    }

    public void ApplySizes(Widget settings)
    {
        TitleIcon.Size = 14 * settings.TitleScale / 100;
        Title.FontSize = 11 * settings.TitleScale / 100;
        Body.FontSize = 14 * settings.TextScale / 100;
        Heading.InvalidateMeasure();
    }
}
