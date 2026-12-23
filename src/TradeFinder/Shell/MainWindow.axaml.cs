using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Lucide.Avalonia;
using TradeFinder.Features.Overlay;
using TradeFinder.Features.Preferences;
using TradeFinder.Features.PriceReports;

namespace TradeFinder.Shell;

public partial class MainWindow : ShadUI.Window
{
    private readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer refreshTimer = new() { Interval = TimeSpan.FromMinutes(30) };
    private bool compact;
    internal MainWindowViewModel ViewModel { get; } = null!;
    internal OverlayWindow Overlay { get; } = null!;

    public MainWindow() => InitializeComponent();

    internal MainWindow(MainWindowViewModel model, OverlayWindow overlay, Func<SettingsViewModel> createSettings)
    {
        ViewModel = model;
        Overlay = overlay;
        AppearanceResources.ApplyAppearance(model.Settings);
        InitializeComponent();
        DataContext = model;
        model.SettingsRequested += async plugins =>
        {
            var dialog = new SettingsWindow(createSettings(), Overlay.NativeWayland);
            if (plugins) dialog.ShowPlugins();
            Overlay.SetSettingsOpen(true);
            try { await dialog.ShowDialog(this); }
            finally { Overlay.SetSettingsOpen(false); }
        };
        model.WebsiteRequested += async website => await Launcher.LaunchUriAsync(website);
        model.AppearanceChanged += () =>
        {
            AppearanceResources.ApplyAppearance(model.Settings);
            Overlay.Apply(model.Settings.Overlay);
            LayoutSummary();
        };
        model.OverlayChanged += UpdateOverlay;
        SizeChanged += (_, _) => LayoutSummary();
        refreshTimer.Tick += async (_, _) => await model.RefreshMarket();
        poll.Tick += (_, _) => model.Poll();
        UpdateOverlay();
        LayoutSummary();
    }

    internal void Start()
    {
        Overlay.Start(this, ViewModel.Settings.ExperimentalWayland);
        poll.Start();
        refreshTimer.Start();
        ViewModel.Start();
    }

    internal void Stop()
    {
        poll.Stop();
        refreshTimer.Stop();
        Overlay.Stop();
    }

    private void UpdateOverlay()
    {
        Indicator.Foreground = (IBrush)Application.Current!.Resources[ViewModel.Telemetry.Balance == null ? "Accent" : "Gain"]!;
        Overlay.Update(ViewModel.Overlay);
    }

    private void LayoutSummary()
    {
        Plan.LayoutSummary(Bounds.Width);
        TelemetryStatus.MaxWidth = Math.Max(165, Bounds.Width - 340);
    }

    private async void OpenImport(object? sender, RoutedEventArgs e)
    {
        var batch = await ImportWindow.Collect(this, ViewModel.ReportTargets(), ViewModel.Plan.SelectedRoute?.ProviderId);
        if (batch != null) ViewModel.ApplyReports(batch);
    }

    private async void OpenHistory(object? sender, RoutedEventArgs e) =>
        await new HistoryDialog(ViewModel.CreateHistory()).ShowDialog(this);

    private void ToggleCompact(object? sender, RoutedEventArgs e)
    {
        compact = !compact;
        WindowState = WindowState.Normal;
        Width = compact ? 640 : 1120;
        Height = compact ? 630 : 830;
        Compact.Content = compact ? "Expand" : "Compact";
        CompactIcon.Kind = compact ? LucideIconKind.Maximize2 : LucideIconKind.Minimize2;
    }
}
