using System.Text.Json;
using System.Windows.Input;
using Avalonia.Media;
using ReactiveUI;
using TradeFinder.Shared;
using static TradeFinder.Features.Preferences.AppearanceResources;

namespace TradeFinder.Features.Preferences;

internal sealed class ColorField(string key, string label, Color initial, Color fallback) : ReactiveObject
{
    public string Key => key;
    public string Label => label;
    public Color Color { get => field; set => this.RaiseAndSetIfChanged(ref field, value); } = initial;
    public void Reset() => Color = fallback;
}

internal sealed class FontField(string key, string label, double initial) : ReactiveObject
{
    public string Key => key;
    public string Label => label;
    public decimal? Scale { get => field; set => this.RaiseAndSetIfChanged(ref field, value); } = (decimal)initial;
}

internal sealed class AppearanceViewModel : ReactiveObject
{
    private readonly Dictionary<string, string> themeColors = [];
    private CancellationTokenSource? download;
    internal HttpClient? ThemeClient { get; set; }
    public ColorField[] PlannerColors { get; }
    public ColorField[] OverlayColors { get; }
    public FontField[] Fonts { get; }
    public ICommand ResetColors { get; }
    public ICommand ResetOverlayColors { get; }
    public ICommand ResetSizes { get; }
    public ICommand ImportTheme { get; }
    public bool IncludeOverlay { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public bool Downloading { get => field; private set => this.RaiseAndSetIfChanged(ref field, value); }
    public string? Status { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public string? Preset
    {
        get => field;
        set
        {
            this.RaiseAndSetIfChanged(ref field, value);
            Status = null;
        }
    }

    public AppearanceViewModel(Settings settings)
    {
        ColorField Field((string Key, string Label, string Default) entry) =>
            new(entry.Key, entry.Label, ReadColor(settings.Colors.GetValueOrDefault(entry.Key), entry.Default),
                Color.Parse(entry.Default));
        PlannerColors = PlannerPalette.Select(Field).ToArray();
        OverlayColors = OverlayPalette.Select(Field).ToArray();
        foreach (var key in ThemeKeys)
            if (settings.Colors.TryGetValue(key, out var value)) themeColors[key] = value;
        PlannerColors.Single(c => c.Key == "PrimaryColor").PropertyChanged += (_, _) =>
            themeColors.Remove("PrimaryForegroundColor");

        Fonts = [
            new("body", "Main text and controls", settings.Scale("body")),
            new("headings", "Headings", settings.Scale("headings")),
            new("supporting", "Supporting text and labels", settings.Scale("supporting")),
            new("profit", "Featured profit amount", settings.Scale("profit"))
        ];
        ResetColors = ReactiveCommand.Create(() =>
        {
            themeColors.Clear();
            Status = null;
            foreach (var field in PlannerColors) field.Reset();
        });
        ResetOverlayColors = ReactiveCommand.Create(() =>
        {
            foreach (var field in OverlayColors) field.Reset();
        });
        ResetSizes = ReactiveCommand.Create(() =>
        {
            foreach (var field in Fonts) field.Scale = 100.5m;
        });
        ImportTheme = ReactiveCommand.CreateFromTask(DownloadTheme);
    }

    public void CancelDownload() => download?.Cancel();

    private async Task DownloadTheme()
    {
        if (Downloading) return;
        using var cancellation = download = new CancellationTokenSource();
        Downloading = true;
        Status = "Downloading colors…";
        try
        {
            var colors = await ShadcnTheme.Download(Preset ?? "", cancellation.Token, ThemeClient);
            if (cancellation.IsCancellationRequested) return;
            foreach (var field in PlannerColors) field.Color = colors[field.Key];
            if (IncludeOverlay)
                foreach (var field in OverlayColors) field.Color = colors[field.Key];
            foreach (var key in ThemeKeys) themeColors[key] = Hex(colors[key]);
            Status = "Colors imported. Review them in Appearance, then click Save settings to apply.";
        }
        catch (InvalidDataException ex) { Status = ex.Message; }
        catch (JsonException) { Status = "shadcn returned an unreadable preset."; }
        catch (OperationCanceledException) { Status = "The download timed out. Try again."; }
        catch (HttpRequestException) { Status = "Could not download the preset. Check your connection and try again."; }
        finally
        {
            download = null;
            Downloading = false;
        }
    }

    public void ApplyTo(Settings settings)
    {
        settings.Colors = PlannerColors.Concat(OverlayColors).ToDictionary(c => c.Key, c => Hex(c.Color));
        foreach (var (key, value) in themeColors) settings.Colors[key] = value;
        settings.FontScales = Fonts.ToDictionary(f => f.Key, f => (double)(f.Scale ?? 100.5m));
    }
}
