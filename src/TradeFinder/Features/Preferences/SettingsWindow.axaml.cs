using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

public partial class SettingsWindow : ShadUI.Window
{
    private readonly Dictionary<string, NumericUpDown> scales = [];
    private IDisposable? hideSaved;
    internal Func<SettingsWindow, string?>? SaveRequested { private get; init; }

    public SettingsWindow() : this(new Settings()) { }
    internal SettingsWindow(Settings settings, bool nativeWayland = false, Storage? storage = null,
        PluginCatalog? catalog = null)
    {
        InitializeComponent();
        Closed += (_, _) => hideSaved?.Dispose();
        storage ??= Storage.Default;
        plugins = catalog ?? new(storage);
        PluginPath.Text = storage.Plugins;
        enabledIds = settings.ActiveIds.ToHashSet();
        options = CopyConfiguration(settings.PluginOptions);
        secrets = CopyConfiguration(settings.PluginSecrets);
        PopulatePlugins();
        Experimental.IsVisible = OperatingSystem.IsLinux();
        Wayland.IsChecked = settings.ExperimentalWayland;
        Backend.Text = nativeWayland ? "Currently using Wayland." : "Currently using X11.";
        if (nativeWayland)
        {
            PassThrough.IsVisible = false;
            OverlayHelp.Text = "Wayland widgets are click-through. Toggle visibility from the tray.";
        }
        if (OperatingSystem.IsWindows())
        {
            PathField.PlaceholderText = @"…\StarCitizen\LIVE\user\client\0\Profiles\default\attributes.xml";
            OverlayHelp.Text = "Ctrl+Shift+Space toggles visibility. Ctrl+Shift+X toggles click-through. Double-click a widget to restore click-through.";
        }
        PathField.Text = settings.TelemetryProfile;
        Passphrase.Text = settings.SessionPassphrase;
        LiveBalance.IsChecked = settings.UseLiveBalance;
        draft = settings.Overlay.Normalize();
        InitializeOverlay();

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

    internal static void ApplyFonts(Settings settings)
    {
        var resources = Application.Current!.Resources;
        resources["BodySize"] = 14 * settings.Scale("body") / 100;
        resources["HeadingSize"] = 20 * settings.Scale("headings") / 100;
        resources["PageSize"] = 28 * settings.Scale("headings") / 100;
        resources["DetailSize"] = 12 * settings.Scale("supporting") / 100;
        resources["ProfitSize"] = 34 * settings.Scale("profit") / 100;
    }

    private async void Browse(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "Choose Star Citizen profile attributes.xml",
            FileTypeFilter = [new("Game profile") { Patterns = ["attributes.xml"] }, FilePickerFileTypes.All]
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) PathField.Text = path;
    }

    private void Reset(object? sender, RoutedEventArgs e)
    {
        foreach (var input in scales.Values) input.Value = 100.5m;
    }

    private void CloseSettings(object? sender, RoutedEventArgs e) => Close();

    private void Save(object? sender, RoutedEventArgs e)
    {
        hideSaved?.Dispose();
        Saved.IsVisible = false;
        if (enabledIds.Count == 0)
        {
            Error.Text = "Enable at least one market provider in Plugins.";
            return;
        }
        string path = PathField.Text?.Trim() ?? "";
        if (path.Length > 0 && (!Path.IsPathFullyQualified(path) || path.Contains((char)0) || path.Length > 4096 || Directory.Exists(path)))
        {
            Error.Text = "Enter an absolute path to attributes.xml or leave it empty.";
            return;
        }
        if (Passphrase.Text is { Length: > 0 } key && !TelemetryMonitor.Valid(key))
        {
            Error.Text = "Use up to 128 printable ASCII characters for the passphrase.";
            return;
        }
        draft.DisplayId = (Monitor.SelectedItem as Display)?.Id ?? "primary";
        draft.Opacity = (double)(Alpha.Value ?? 90);
        draft.Enabled = Enabled.IsChecked == true;
        draft.ClickThrough = PassThrough.IsChecked == true;
        if (SaveRequested == null) return;
        Error.Text = SaveRequested(this);
        ConfigurationChanged = false;
        if (Error.Text != null) return;
        Saved.IsVisible = true;
        hideSaved = DispatcherTimer.RunOnce(() => Saved.IsVisible = false, TimeSpan.FromSeconds(2));
    }

    private static Dictionary<string, Dictionary<string, string>> CopyConfiguration(
        Dictionary<string, Dictionary<string, string>> values) =>
        values.ToDictionary(p => p.Key, p => new Dictionary<string, string>(p.Value));

    internal void ApplyTo(Settings settings)
    {
        settings.EnableSources(enabledIds.ToArray());
        settings.PluginOptions = CopyConfiguration(options);
        settings.PluginSecrets = CopyConfiguration(secrets);
        settings.ExperimentalWayland = Wayland.IsChecked == true;
        settings.TelemetryProfile = PathField.Text?.Trim() ?? "";
        settings.SessionPassphrase = Passphrase.Text ?? "";
        settings.UseLiveBalance = LiveBalance.IsChecked == true;
        settings.Overlay = draft.Normalize();
        settings.FontScales = scales.ToDictionary(x => x.Key, x => (double)(x.Value.Value ?? 100.5m));
    }
}
