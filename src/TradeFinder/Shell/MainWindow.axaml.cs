using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Features.Overlay;
using TradeFinder.Features.Preferences;
using TradeFinder.Features.PriceReports;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;

namespace TradeFinder.Shell;

public partial class MainWindow : ShadUI.Window
{
    private readonly Storage storage;
    private readonly Settings settings;
    private readonly Planner planner;
    private readonly MarketSession markets;
    private readonly TelemetrySession telemetry = new();
    private readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer refreshTimer = new() { Interval = TimeSpan.FromMinutes(30) };
    private bool compact;
    private long ageMinute;
    internal RoutePanel Plan { get; }
    internal OverlayWindow Overlay { get; }

    public MainWindow() : this(Storage.Default) { }

    internal MainWindow(Storage storage) : this(storage, storage.Load()) { }

    internal MainWindow(Storage storage, (Settings Settings, Market? Market, string? Warning) state)
    {
        this.storage = storage;
        (settings, var cache, var warning) = state;
        markets = new(storage, settings, cache);
        planner = new(settings);
        SettingsWindow.ApplyAppearance(settings);
        InitializeComponent();
        Overlay = new(settings.Overlay, Notify);
        Plan = new(planner);
        PlanHost.Content = Plan;
        Plan.SettingsChanged += () => { Save(); RenderPlanner(); };
        Plan.RouteSelected += ShowTrade;
        Plan.SetupRequested += async () => await ShowSettings();
        markets.Warning += Notify;
        markets.StatusChanged += ShowMarketStatus;
        markets.MarketUpdated += () =>
        {
            planner.SetMarkets(markets.ActiveMarkets);
            RenderPlanner();
        };
        if (warning != null) Notify(warning);
        markets.LoadCaches();
        planner.SetMarkets(markets.ActiveMarkets);
        SizeChanged += (_, _) => LayoutSummary();
        Refresh.Click += async (_, _) => await RefreshMarket();
        refreshTimer.Tick += async (_, _) => await RefreshMarket();
        poll.Tick += (_, _) => Poll();
        RenderPlanner();
    }

    internal void Start()
    {
        Overlay.Start(this, settings.ExperimentalWayland);
        poll.Start();
        refreshTimer.Start();
        Connect();
        _ = RefreshMarket();
    }

    internal void Stop()
    {
        markets.Stop();
        telemetry.Stop();
        poll.Stop();
        refreshTimer.Stop();
        Overlay.Stop();
    }

    private void Notify(string message)
    {
        Notice.IsVisible = true;
        Notice.Text = message;
    }

    private void Save()
    {
        if (TrySave() is { } warning) Notify(warning);
    }

    private string? TrySave()
    {
        try { storage.Save(settings); return null; }
        catch (Exception ex) { return $"Changes are active for this session only. {ex.Message}"; }
    }

    private void Connect()
    {
        _ = telemetry.ConnectAsync(settings.TelemetryProfile, settings.SessionPassphrase);
        Poll();
    }

    private void Poll()
    {
        var snapshot = telemetry.Latest;
        var previous = planner.Telemetry;
        if (snapshot != null && snapshot != previous)
        {
            planner.Detect(snapshot);
            if (snapshot.Name != previous.Name || snapshot.SystemName != previous.SystemName ||
                snapshot.Balance != previous.Balance || snapshot.Status != previous.Status ||
                snapshot.VehicleClass != previous.VehicleClass || snapshot.VehicleName != previous.VehicleName)
            {
                RenderPlanner();
                return;
            }
            ShowTelemetry();
            Overlay.Update(planner, markets.Label);
        }
        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60 != ageMinute) ShowTrade();
    }

    private void ShowTelemetry()
    {
        var state = planner.Telemetry;
        TelemetryStatus.Text = state.Detail;
        ToolTip.SetTip(TelemetryStatus, string.Join("\n", new[] { state.Hierarchy ?? state.Label,
            state.Id, state.Vehicle, state.Travel }.Where(s => !string.IsNullOrEmpty(s))));
        Indicator.Fill = (IBrush)Application.Current!.Resources[state.Balance == null ? "Accent" : "Gain"]!;
    }

    internal Task RefreshMarket(bool restart = false) => markets.RefreshAsync(restart);

    private void ShowMarketStatus()
    {
        Refresh.IsEnabled = !markets.IsRefreshing;
        MarketError.IsVisible = markets.Errors.Count > 0;
        MarketError.Text = string.Join("\n", markets.Errors);
        if (markets.IsRefreshing) Sync.Text = "Syncing…";
        else ShowTrade();
    }

    private void RenderPlanner()
    {
        LayoutSummary();
        var single = settings.AdditionalSources.Length == 0;
        SourceLink.Content = markets.Label + (single && markets.Website != null ? " ↗" : "");
        SourceLink.IsEnabled = !single || markets.Website != null;
        ToolTip.SetTip(SourceLink, string.Join("\n", settings.ActiveIds.Select(id =>
            $"{markets.ProviderName(id)} · {(markets.GetMarket(id) is { } data ? Routes.Age(data.FetchedAt) : "Offline")}")));
        Import.IsEnabled = planner.Book.Entries.Length > 0;
        History.Content = $"Price overrides ({settings.ActiveIds.Sum(id => settings.Reports(id).Count)})";
        ShowTelemetry();
        Plan.Render();
        ShowTrade();
    }

    private void ShowTrade()
    {
        ageMinute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        var fetched = planner.Book.FetchedAt;
        if (!markets.IsRefreshing) Sync.Text = fetched == null ? "Offline" : Routes.Age(fetched.Value);
        Overlay.Update(planner, markets.Label);
        Plan.ShowTrade(markets.Label);
    }

    private void LayoutSummary()
    {
        Plan.LayoutSummary(Bounds.Width);
        TelemetryStatus.MaxWidth = Math.Max(165, Bounds.Width - 340);
    }

    private async void OpenSettings(object? sender, RoutedEventArgs e) => await ShowSettings();

    private async Task ShowSettings(bool showPlugins = false)
    {
        var dialog = new SettingsWindow(settings, Overlay.NativeWayland, storage, markets.Plugins)
        {
            SaveRequested = ApplySettings
        };
        if (showPlugins) dialog.ShowPlugins();
        Overlay.SetSettingsOpen(true);
        try { await dialog.ShowDialog(this); }
        finally { Overlay.SetSettingsOpen(false); }
    }

    private string? ApplySettings(SettingsWindow dialog)
    {
        var previous = (settings.TelemetryProfile, settings.SessionPassphrase);
        var oldSources = settings.ActiveIds;
        dialog.ApplyTo(settings);
        var switched = !oldSources.SequenceEqual(settings.ActiveIds);
        if (switched)
        {
            markets.LoadCaches();
            planner.SetMarkets(markets.ActiveMarkets, reset: true);
        }
        else planner.Calculate(keepSelection: true);
        SettingsWindow.ApplyAppearance(settings);
        var warning = TrySave();
        Overlay.Apply(settings.Overlay);
        if (!telemetry.Started || previous != (settings.TelemetryProfile, settings.SessionPassphrase)) Connect();
        RenderPlanner();
        if (switched || dialog.ConfigurationChanged)
            _ = RefreshMarket(restart: true);
        return warning;
    }

    private async void OpenImport(object? sender, RoutedEventArgs e)
    {
        var targets = planner.Book.Entries.Select(entry =>
            new ReportTarget(entry.Provider, entry.NativeId(planner.Origin?.Id))).ToArray();
        if (await ImportWindow.Collect(this, targets, planner.Active?.ProviderId) is not { } batch) return;
        settings.Apply(batch.Reports, batch.ProviderId);
        ReportsChanged();
    }

    private async void OpenHistory(object? sender, RoutedEventArgs e) =>
        await new HistoryDialog(settings, markets, ReportsChanged).ShowDialog(this);

    private void ReportsChanged()
    {
        planner.Calculate();
        Save();
        RenderPlanner();
    }

    private void ToggleCompact(object? sender, RoutedEventArgs e)
    {
        compact = !compact;
        WindowState = WindowState.Normal;
        Width = compact ? 640 : 1120;
        Height = compact ? 630 : 830;
        Compact.Content = compact ? "Expand" : "Compact";
    }

    private async void OpenSource(object? sender, RoutedEventArgs e)
    {
        if (settings.AdditionalSources.Length > 0) await ShowSettings(showPlugins: true);
        else if (markets.Website is { } website) await Launcher.LaunchUriAsync(website);
    }
}
