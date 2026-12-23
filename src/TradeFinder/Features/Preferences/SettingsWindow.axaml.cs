using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

public partial class SettingsWindow : ShadUI.Window
{
    private readonly SettingsViewModel model;
    private IDisposable? hideSaved;
    internal SettingsViewModel ViewModel => model;

    public SettingsWindow() : this(new Settings()) { }
    internal SettingsWindow(Settings settings, bool nativeWayland = false, Storage? storage = null,
        PluginCatalog? catalog = null) : this(new SettingsViewModel(settings, storage ?? Storage.Default, catalog), nativeWayland) { }

    internal SettingsWindow(SettingsViewModel model, bool nativeWayland)
    {
        this.model = model;
        InitializeComponent();
        DataContext = model;
        model.Saved += () =>
        {
            Saved.IsVisible = true;
            hideSaved?.Dispose();
            hideSaved = DispatcherTimer.RunOnce(() => Saved.IsVisible = false, TimeSpan.FromSeconds(2));
        };
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.Error)) Saved.IsVisible = false;
        };
        model.Appearance.PropertyChanged += (_, _) =>
        {
            if (model.Appearance.Downloading) Saved.IsVisible = false;
        };
        Closed += (_, _) =>
        {
            model.Appearance.CancelDownload();
            hideSaved?.Dispose();
        };
        LinuxDisplay.IsVisible = OperatingSystem.IsLinux();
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
        InitializeAppearance();
        InitializeOverlay();
    }

    private async void Browse(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "Choose Star Citizen profile attributes.xml",
            FileTypeFilter = [new("Game profile") { Patterns = ["attributes.xml"] }, FilePickerFileTypes.All]
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) model.Profile = path;
    }

    private void CloseSettings(object? sender, RoutedEventArgs e) => Close();
}
