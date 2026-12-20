using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Web;
using Avalonia.Media;

namespace TradeFinder.Features.Preferences;

internal static class ShadcnTheme
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(15),
        MaxResponseContentBufferSize = 256 * 1024
    };

    internal static async Task<Dictionary<string, Color>> Download(string input, CancellationToken token,
        HttpClient? client = null)
    {
        var preset = input.Trim();
        if (Uri.TryCreate(preset, UriKind.Absolute, out var url) && url.Scheme == "https" &&
            url.Host == "ui.shadcn.com" && url.IsDefaultPort && url.UserInfo == "" &&
            url.AbsolutePath.TrimEnd('/') == "/create")
            preset = HttpUtility.ParseQueryString(url.Query)["preset"] ?? "";

        if (preset.Length is < 1 or > 64 || !preset.All(char.IsAsciiLetterOrDigit))
            throw new InvalidDataException("Paste a shadcn Create link with a preset or enter the preset code.");

        using var response = await (client ?? Client).GetAsync($"https://ui.shadcn.com/init?preset={preset}", token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound)
            throw new InvalidDataException("shadcn didn't recognize that preset. Check the link and try again.");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        if (json.RootElement.ValueKind != JsonValueKind.Object ||
            !json.RootElement.TryGetProperty("cssVars", out var vars) || vars.ValueKind != JsonValueKind.Object ||
            !vars.TryGetProperty("dark", out var dark) || dark.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("The preset has no dark palette.");

        Color Read(string key, Color? backdrop = null)
        {
            if (!dark.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String)
                throw new InvalidDataException($"The preset is missing the {key} color.");
            return ParseColor(value.GetString()!, backdrop);
        }

        var card = Read("card");
        var border = Read("border", card);
        var highlight = Read("chart-2");
        return new()
        {
            ["WindowBackgroundColor"] = Read("background"),
            ["ForegroundColor"] = Read("foreground"),
            ["HeadingColor"] = Read("card-foreground"),
            ["DetailColor"] = Read("muted-foreground"),
            ["PrimaryColor"] = Read("primary"),
            ["PrimaryForegroundColor"] = Read("primary-foreground"),
            ["HighlightColor"] = highlight,
            ["ProfitColor"] = Read("chart-1"),
            ["WarningColor"] = Read("destructive"),
            ["TitleBarBackgroundColor"] = Read("sidebar"),
            ["CardBackgroundColor"] = card,
            ["BorderColor"] = border,
            ["SelectionColor"] = Read("secondary"),
            ["OverlayTitleColor"] = highlight,
            ["OverlayTextColor"] = Read("card-foreground"),
            ["OverlayBackgroundColor"] = card,
            ["OverlayBorderColor"] = border
        };
    }

    private static Color ParseColor(string css, Color? backdrop)
    {
        if (css.Length == 7 && css[0] == '#' && Color.TryParse(css, out var hex)) return hex;
        const string error = "The preset uses an unsupported color format.";
        if (!css.StartsWith("oklch(", StringComparison.Ordinal) || !css.EndsWith(')'))
            throw new InvalidDataException(error);

        static double Number(string text, double max)
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ||
                !double.IsFinite(n) || n < 0 || n > max) throw new InvalidDataException(error);
            return n;
        }

        var parts = css[6..^1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 && !(parts.Length == 5 && parts[3] == "/" && backdrop.HasValue))
            throw new InvalidDataException(error);
        var lightness = Number(parts[0], 1);
        var chroma = Number(parts[1], 1);
        var hue = Number(parts[2], 360) * Math.PI / 180;
        var alpha = parts.Length == 3 ? 1 : parts[4].EndsWith('%')
            ? Number(parts[4][..^1], 100) / 100 : Number(parts[4], 1);

        // Convert OKLCH through Oklab to linear sRGB, then flatten translucent borders on the card.
        var a = chroma * Math.Cos(hue);
        var b = chroma * Math.Sin(hue);
        var l = Math.Pow(lightness + 0.3963377774 * a + 0.2158037573 * b, 3);
        var m = Math.Pow(lightness - 0.1055613458 * a - 0.0638541728 * b, 3);
        var s = Math.Pow(lightness - 0.0894841775 * a - 1.2914855480 * b, 3);

        byte Channel(double linear, byte background)
        {
            var srgb = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
            return (byte)Math.Round(Math.Clamp(srgb, 0, 1) * 255 * alpha + background * (1 - alpha));
        }

        return Color.FromRgb(
            Channel(4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s, backdrop?.R ?? 0),
            Channel(-1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s, backdrop?.G ?? 0),
            Channel(-0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s, backdrop?.B ?? 0));
    }
}
