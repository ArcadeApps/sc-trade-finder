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
    private readonly Dictionary<string, ColorPicker> colorPickers = [];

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
        var sample = new TextBlock { Text = $"{settings.Cargo:N0} SCU available\n{settings.Budget:N0} aUEC budget" };
        OverlaySample.Content = OverlayWindow.CreateWidget("cargo", sample, key =>
        {
            var picker = colorPickers[key + "Color"];
            var brush = new SolidColorBrush(picker.Color);
            picker.ColorChanged += (_, e) => brush.Color = e.NewColor;
            return brush;
        });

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
        resources["PrimaryForegroundColor"] = Luminance(primary) < 0.19 ? Colors.White : Color.Parse("#170E2C");
    }

    private static double Luminance(Color color)
    {
        static double Linear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(color.R / 255d) + 0.7152 * Linear(color.G / 255d) + 0.0722 * Linear(color.B / 255d);
    }
}
