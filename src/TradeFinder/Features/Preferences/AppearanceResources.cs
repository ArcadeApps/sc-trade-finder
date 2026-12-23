using Avalonia;
using Avalonia.Media;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

internal static class AppearanceResources
{
    // These colors accompany the planner palette but have no individual pickers.
    internal static readonly string[] ThemeKeys =
        ["PrimaryForegroundColor", "TitleBarBackgroundColor", "CardBackgroundColor", "BorderColor", "SelectionColor"];

    internal static readonly (string Key, string Label, string Default)[] PlannerPalette =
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

    internal static readonly (string Key, string Label, string Default)[] OverlayPalette =
    [
        ("OverlayTitleColor", "Widget titles", "#BDA6FF"),
        ("OverlayTextColor", "Widget text", "#FFFFFF"),
        ("OverlayBackgroundColor", "Widget background", "#13131F"),
        ("OverlayBorderColor", "Widget border", "#554776")
    ];

    internal static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    internal static Color ReadColor(string? value, string fallback) =>
        value is { Length: 7 } && value[0] == '#' && Color.TryParse(value, out var color)
            ? color : Color.Parse(fallback);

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
