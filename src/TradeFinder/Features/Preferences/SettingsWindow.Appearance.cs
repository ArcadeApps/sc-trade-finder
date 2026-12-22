using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using TradeFinder.Features.Overlay;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

public partial class SettingsWindow
{
    private readonly Dictionary<string, NumericUpDown> scales = [];
    private readonly Dictionary<string, OverlayWidget> samples = [];
    private bool loadingSizes;
    private readonly Dictionary<string, ColorPicker> colorPickers = [];
    private readonly Dictionary<string, string> themeColors = [];
    internal HttpClient? ThemeClient { private get; set; }

    // These colors accompany the planner palette but have no individual pickers.
    private static readonly string[] ThemeKeys =
        ["PrimaryForegroundColor", "TitleBarBackgroundColor", "CardBackgroundColor", "BorderColor", "SelectionColor"];

    private static readonly (string Key, string Label, string Default)[] PlannerPalette =
    [
        ("ForegroundColor", "Main text and controls", "#E5E5E5"),
        ("HeadingColor", "Headings", "#E5E5E5"),
        ("DetailColor", "Supporting text and labels", "#AAAABC"),
        ("PrimaryColor", "Primary buttons and controls", "#A78BFA"),
        ("HighlightColor", "Route highlights", "#BDA6FF"),
        ("ProfitColor", "Profit and success messages", "#64E2B1"),
        ("WarningColor", "Warnings and errors", "#F6C781"),
        ("WindowBackgroundColor", "Window background", "#0E0E14")
    ];

    private static readonly (string Key, string Label, string Default)[] OverlayPalette =
    [
        ("OverlayTitleColor", "Widget titles", "#BDA6FF"),
        ("OverlayTextColor", "Widget text", "#FFFFFF"),
        ("OverlayBackgroundColor", "Widget background", "#13131F"),
        ("OverlayBorderColor", "Widget border", "#554776")
    ];

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static Color ReadColor(string? value, string fallback) =>
        value is { Length: 7 } && value[0] == '#' && Color.TryParse(value, out var color)
            ? color : Color.Parse(fallback);

    private void AddColorFields(Settings settings, Panel fields, (string Key, string Label, string Default)[] palette)
    {
        foreach (var (key, label, fallback) in palette)
        {
            var picker = new ColorPicker
            {
                Color = ReadColor(settings.Colors.GetValueOrDefault(key), fallback),
                IsAlphaEnabled = false,
                IsAlphaVisible = false
            };
            AutomationProperties.SetName(picker, label);
            colorPickers[key] = picker;
            fields.Children.Add(new StackPanel
            {
                Spacing = 5,
                Children = { new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }, picker }
            });
        }
    }

    private void InitializeAppearance(Settings settings)
    {
        AddColorFields(settings, ColorFields, PlannerPalette);
        AddColorFields(settings, OverlayColorFields, OverlayPalette);
        foreach (var key in ThemeKeys)
            if (settings.Colors.TryGetValue(key, out var value)) themeColors[key] = value;
        colorPickers["PrimaryColor"].ColorChanged += (_, _) => themeColors.Remove("PrimaryForegroundColor");
        ThemePreset.TextChanging += (_, _) => ThemeStatus.IsVisible = false;
        var brushes = new Dictionary<string, IBrush>();
        foreach (var (key, _, _) in OverlayPalette)
        {
            var picker = colorPickers[key];
            var brush = new SolidColorBrush(picker.Color);
            picker.ColorChanged += (_, e) => brush.Color = e.NewColor;
            brushes[key[..^"Color".Length]] = brush;
        }
        foreach (var (id, label) in OverlayContent.Labels)
        {
            var sample = new OverlayWidget(id, label, draft.Widgets[id], brushes)
            {
                Text = id switch
                {
                    "route" => "Gold  ·  120 SCU\nShubin Mining Facility SMO-18 → Area18\n120,000 aUEC · Market",
                    "location" => "Freelancer · Stanton\nHydrogen 85% · Quantum 72%\nArea18 · ETA 02:15",
                    "cargo" => $"{settings.Cargo:N0} SCU available\n{settings.Budget:N0} aUEC budget",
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

        foreach (var (group, title) in new Dictionary<string, string>
        {
            ["body"] = "Main text and controls",
            ["headings"] = "Headings",
            ["supporting"] = "Supporting text and labels",
            ["profit"] = "Featured profit amount"
        })
        {
            var input = new NumericUpDown
            {
                Minimum = 80,
                Maximum = 200,
                Increment = 0.5m,
                Value = (decimal)settings.Scale(group),
                Width = 160,
                FormatString = "0.0"
            };
            scales[group] = input;
            DockPanel.SetDock(input, Dock.Right);
            Scales.Children.Add(new DockPanel
            {
                Children = { input,
                new TextBlock { Text = title, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center } }
            });
        }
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

    private async void ImportTheme(object? sender, RoutedEventArgs e)
    {
        using var cancellation = new CancellationTokenSource();
        void Cancel(object? sender, EventArgs args) => cancellation.Cancel();
        void EnableEditing(bool enabled)
        {
            ImportThemeButton.IsEnabled = enabled;
            ThemePreset.IsEnabled = enabled;
            IncludeOverlay.IsEnabled = enabled;
            Appearance.IsEnabled = enabled;
            SaveButton.IsEnabled = enabled;
        }

        Closed += Cancel;
        EnableEditing(false);
        Saved.IsVisible = false;
        ThemeStatus.IsVisible = true;
        ThemeStatus.Text = "Downloading colors…";
        try
        {
            var colors = await ShadcnTheme.Download(ThemePreset.Text ?? "", cancellation.Token, ThemeClient);
            if (cancellation.IsCancellationRequested) return;
            foreach (var (key, _, _) in PlannerPalette) colorPickers[key].Color = colors[key];
            if (IncludeOverlay.IsChecked == true)
                foreach (var (key, _, _) in OverlayPalette) colorPickers[key].Color = colors[key];
            foreach (var key in ThemeKeys) themeColors[key] = Hex(colors[key]);
            ThemeStatus.Text = "Colors imported. Review them in Appearance, then click Save settings to apply.";
        }
        catch (InvalidDataException ex) { ThemeStatus.Text = ex.Message; }
        catch (JsonException) { ThemeStatus.Text = "shadcn returned an unreadable preset."; }
        catch (OperationCanceledException) { ThemeStatus.Text = "The download timed out. Try again."; }
        catch (HttpRequestException) { ThemeStatus.Text = "Could not download the preset. Check your connection and try again."; }
        finally
        {
            Closed -= Cancel;
            EnableEditing(true);
        }
    }

    internal static void ApplyAppearance(Settings settings)
    {
        ApplyColors(settings.Colors);
        var resources = Application.Current!.Resources;
        resources["BodySize"] = 14 * settings.Scale("body") / 100;
        resources["HeadingSize"] = 20 * settings.Scale("headings") / 100;
        resources["PageSize"] = 28 * settings.Scale("headings") / 100;
        resources["DetailSize"] = 12 * settings.Scale("supporting") / 100;
        resources["ProfitSize"] = 34 * settings.Scale("profit") / 100;
    }

    private void ResetSizes(object? sender, RoutedEventArgs e)
    {
        foreach (var input in scales.Values) input.Value = 100.5m;
    }

    private void ResetColors(object? sender, RoutedEventArgs e)
    {
        themeColors.Clear();
        ThemeStatus.IsVisible = false;
        foreach (var (key, _, fallback) in PlannerPalette) colorPickers[key].Color = Color.Parse(fallback);
    }

    private void ResetOverlayColors(object? sender, RoutedEventArgs e)
    {
        foreach (var (key, _, fallback) in OverlayPalette) colorPickers[key].Color = Color.Parse(fallback);
    }

    internal static void ApplyColors(Dictionary<string, string> colors)
    {
        var resources = Application.Current!.Resources;
        foreach (var (key, _, fallback) in PlannerPalette.Concat(OverlayPalette))
            resources[key] = ReadColor(colors.GetValueOrDefault(key), fallback);

        var primary = (Color)resources["PrimaryColor"]!;
        resources["PrimaryColor75"] = Color.FromArgb(191, primary.R, primary.G, primary.B);
        resources["PrimaryColor50"] = Color.FromArgb(128, primary.R, primary.G, primary.B);
        resources["PrimaryColor10"] = Color.FromArgb(25, primary.R, primary.G, primary.B);
        resources["PrimaryForegroundColor"] = ReadColor(colors.GetValueOrDefault("PrimaryForegroundColor"),
            Luminance(primary) < 0.19 ? "#FFFFFF" : "#170E2C");

        var card = colors.GetValueOrDefault("CardBackgroundColor");
        var border = colors.GetValueOrDefault("BorderColor");
        var selection = colors.GetValueOrDefault("SelectionColor");
        resources["TitleBarBackgroundColor"] = ReadColor(colors.GetValueOrDefault("TitleBarBackgroundColor"), "#14141D");
        resources["CardBackgroundColor"] = ReadColor(card, "#171721");
        resources["EmptyCardColor"] = ReadColor(card, "#191625");
        resources["RecommendationColor"] = ReadColor(card, "#1B1829");
        resources["ProfitPanelColor"] = card == null ? Color.Parse("#12151E") : resources["WindowBackgroundColor"];
        resources["BorderColor"] = ReadColor(border, "#323240");
        resources["EmptyBorderColor"] = ReadColor(border, "#39304F");
        resources["RecommendationBorderColor"] = ReadColor(border, "#42365E");
        resources["StatusBorderColor"] = ReadColor(border, "#30303D");
        resources["SelectionColor"] = ReadColor(selection, "#211E31");
        resources["SelectedRowColor"] = ReadColor(selection, "#29223F");
    }

    private static double Luminance(Color color)
    {
        static double Linear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(color.R / 255d) + 0.7152 * Linear(color.G / 255d) + 0.0722 * Linear(color.B / 255d);
    }
}
