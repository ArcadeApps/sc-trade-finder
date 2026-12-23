using Avalonia.Media;
using Avalonia.Interactivity;
using TradeFinder.Features.Overlay;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

public partial class SettingsWindow
{
    private readonly Dictionary<string, OverlayWidget> samples = [];
    private bool loadingSizes;

    private void InitializeAppearance()
    {
        var brushes = new Dictionary<string, IBrush>();
        foreach (var field in model.Appearance.OverlayColors)
        {
            var brush = new SolidColorBrush(field.Color);
            field.PropertyChanged += (_, _) => brush.Color = field.Color;
            brushes[field.Key[..^"Color".Length]] = brush;
        }
        foreach (var (id, label) in OverlayContent.Labels)
        {
            var sample = new OverlayWidget(id, label, draft.Widgets[id], brushes)
            {
                Text = id switch
                {
                    "route" => "Gold  ·  120 SCU\nShubin Mining Facility SMO-18 → Area18\n120,000 aUEC · Market",
                    "location" => "Freelancer · Stanton\nHydrogen 85% · Quantum 72%\nArea18 · ETA 02:15",
                    "cargo" => $"{model.Cargo:N0} SCU available\n{model.Budget:N0} aUEC budget",
                    _ => "Market synced  ·  2 min ago\nVerify community prices in game."
                }
            };
            samples[id] = sample;
            tileSizes[id] = OffscreenLayout.Measure(sample);
        }
        SizeWidget.ItemsSource = OverlayContent.Labels.Values.ToArray();
        SizeWidget.SelectionChanged += (_, _) => ShowOverlaySizes();
        SizeWidget.SelectedIndex = 0;
        OverlayTitleScale.ValueChanged += (_, _) => EditOverlaySizes();
        OverlayTextScale.ValueChanged += (_, _) => EditOverlaySizes();
    }

    private void ShowOverlaySizes()
    {
        if (SizeWidget.SelectedIndex < 0) return;
        var id = keys[SizeWidget.SelectedIndex];
        loadingSizes = true;
        OverlayTitleScale.Value = (decimal)draft.Widgets[id].TitleScale;
        OverlayTextScale.Value = (decimal)draft.Widgets[id].TextScale;
        OverlaySample.Content = samples[id];
        loadingSizes = false;
    }

    private void EditOverlaySizes()
    {
        if (loadingSizes || SizeWidget.SelectedIndex < 0) return;
        SetOverlaySizes(keys[SizeWidget.SelectedIndex], (double)(OverlayTitleScale.Value ?? 100),
            (double)(OverlayTextScale.Value ?? 100));
        ShowPlacement();
    }

    private void SetOverlaySizes(string id, double title, double text)
    {
        var widget = draft.Widgets[id] with
        {
            TitleScale = Settings.NormalizeScale(title), TextScale = Settings.NormalizeScale(text)
        };
        draft.Widgets[id] = widget;
        samples[id].ApplySizes(widget);
        tileSizes[id] = OffscreenLayout.Measure(samples[id]);
    }

    private void CopyOverlaySizes(object? sender, RoutedEventArgs e)
    {
        var source = draft.Widgets[keys[SizeWidget.SelectedIndex]];
        foreach (var id in keys) SetOverlaySizes(id, source.TitleScale, source.TextScale);
        ShowPlacement();
    }

    private void ResetOverlaySizes(object? sender, RoutedEventArgs e)
    {
        foreach (var id in keys) SetOverlaySizes(id, 100, 100);
        ShowOverlaySizes();
        ShowPlacement();
    }
}
