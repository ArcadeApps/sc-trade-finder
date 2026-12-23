using System.Windows.Input;
using ReactiveUI;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Features.Overlay;
using TradeFinder.Features.Preferences;
using TradeFinder.Features.PriceReports;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;

namespace TradeFinder.Shell;

internal sealed class MainWindowViewModel : ReactiveObject, IDisposable
{
    private readonly Storage storage;
    private readonly MarketSession markets;
    private readonly TelemetrySession telemetry;
    private readonly Planner planner;
    private long ageMinute;
    internal Settings Settings => planner.Settings;
    public RoutePanelViewModel Plan { get; }
    public ICommand Refresh { get; }
    public event Action? OverlayChanged;
    public event Action? AppearanceChanged;
    public event Action<bool>? SettingsRequested;
    public event Action<Uri>? WebsiteRequested;
    public ICommand OpenSettings { get; }
    public ICommand OpenSource { get; }

    public MainWindowViewModel(Storage storage, MarketSession markets, TelemetrySession telemetry,
        RoutePanelViewModel plan, string? warning)
    {
        this.storage = storage;
        this.markets = markets;
        this.telemetry = telemetry;
        Plan = plan;
        planner = plan.Planner;
        Notice = warning;
        Refresh = ReactiveCommand.CreateFromTask(() => RefreshMarket());
        OpenSettings = ReactiveCommand.Create(RequestSettings);
        OpenSource = ReactiveCommand.Create(() =>
        {
            if (MultipleProviders) SettingsRequested?.Invoke(true);
            else if (markets.Website is { } website) WebsiteRequested?.Invoke(website);
        });
        Plan.SettingsChanged += PlanChanged;
        Plan.RouteSelected += UpdateOverlay;
        Plan.SetupRequested += RequestSettings;
        markets.Warning += Notify;
        markets.StatusChanged += UpdateMarketStatus;
        markets.MarketUpdated += UpdateMarkets;
        markets.LoadCaches();
        UpdateMarkets();
    }

    public string? Notice { get => field; private set => this.RaiseAndSetIfChanged(ref field, value); }
    public string MarketError => string.Join("\n", markets.Errors);
    public bool CanRefresh => !markets.IsRefreshing;
    public string Sync => markets.IsRefreshing ? "Syncing…" :
        planner.Book.FetchedAt is { } fetched ? Routes.Age(fetched) : "Offline";
    private bool MultipleProviders => Settings.AdditionalSources.Length > 0;
    public bool OpensWebsite => !MultipleProviders && markets.Website != null;
    public bool CanOpenSource => MultipleProviders || OpensWebsite;
    public string SourceLabel => markets.Label;
    public string SourceDetails => string.Join("\n", Settings.ActiveIds.Select(id =>
        $"{markets.ProviderName(id)} · {(markets.GetMarket(id) is { } data ? Routes.Age(data.FetchedAt) : "Offline")}"));
    public bool CanImport => planner.Book.Entries.Length > 0;
    public string HistoryLabel => $"Price overrides ({Settings.ActiveIds.Sum(id => Settings.Reports(id).Count)})";
    public TelemetrySnapshot Telemetry => planner.Telemetry;
    public string TelemetryDetails => string.Join("\n", new[] { Telemetry.Hierarchy ?? Telemetry.Label,
        Telemetry.Id, Telemetry.Vehicle, Telemetry.Travel }.Where(s => !string.IsNullOrEmpty(s)));

    public void Start()
    {
        Connect();
        _ = RefreshMarket();
    }

    public void Dispose()
    {
        Plan.SettingsChanged -= PlanChanged;
        Plan.RouteSelected -= UpdateOverlay;
        Plan.SetupRequested -= RequestSettings;
        markets.Warning -= Notify;
        markets.StatusChanged -= UpdateMarketStatus;
        markets.MarketUpdated -= UpdateMarkets;
    }

    private void RequestSettings() => SettingsRequested?.Invoke(false);
    public void Notify(string message) => Notice = message;
    private void Save()
    {
        if (TrySave() is { } warning) Notify(warning);
    }

    private string? TrySave()
    {
        try { storage.Save(Settings); return null; }
        catch (Exception ex) { return $"Changes are active for this session only. {ex.Message}"; }
    }

    private void Connect()
    {
        _ = telemetry.ConnectAsync(Settings.TelemetryProfile, Settings.SessionPassphrase);
        Poll();
    }

    public void Poll()
    {
        var previous = Telemetry;
        if (telemetry.Latest is { } snapshot && snapshot != previous)
        {
            planner.Detect(snapshot);
            if (snapshot.Name != previous.Name || snapshot.SystemName != previous.SystemName ||
                snapshot.Balance != previous.Balance || snapshot.Status != previous.Status ||
                snapshot.VehicleClass != previous.VehicleClass || snapshot.VehicleName != previous.VehicleName ||
                snapshot.NeedsSetup != previous.NeedsSetup)
            {
                UpdatePlanner();
                return;
            }
            this.RaisePropertyChanged(nameof(Telemetry));
            this.RaisePropertyChanged(nameof(TelemetryDetails));
            OverlayChanged?.Invoke();
        }
        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60 != ageMinute) UpdateTrade();
    }

    public Task RefreshMarket(bool restart = false) => markets.RefreshAsync(restart);

    private void UpdateMarketStatus()
    {
        this.RaisePropertyChanged(nameof(CanRefresh));
        this.RaisePropertyChanged(nameof(MarketError));
        if (markets.IsRefreshing) this.RaisePropertyChanged(nameof(Sync));
        else UpdateTrade();
    }

    private void UpdateMarkets()
    {
        planner.SetMarkets(markets.ActiveMarkets);
        UpdatePlanner();
    }

    private void PlanChanged()
    {
        Save();
        UpdateOverlay();
    }

    private void UpdatePlanner()
    {
        Plan.Refresh(markets.Label);
        this.RaisePropertyChanged(string.Empty);
        UpdateOverlay();
    }

    private void UpdateTrade()
    {
        ageMinute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        this.RaisePropertyChanged(nameof(Sync));
        this.RaisePropertyChanged(nameof(SourceDetails));
        Plan.RefreshTrade();
        OverlayChanged?.Invoke();
    }

    public OverlaySummary Overlay => OverlaySummary.From(planner, markets.Label);
    private void UpdateOverlay() => OverlayChanged?.Invoke();

    public string? ApplySettings(SettingsViewModel draft)
    {
        var previous = (Settings.TelemetryProfile, Settings.SessionPassphrase);
        var oldSources = Settings.ActiveIds;
        draft.ApplyTo(Settings);
        var switched = !oldSources.SequenceEqual(Settings.ActiveIds);
        if (switched)
        {
            markets.LoadCaches();
            planner.SetMarkets(markets.ActiveMarkets, reset: true);
        }
        else planner.Calculate(keepSelection: true);
        AppearanceChanged?.Invoke();
        var warning = TrySave();
        if (!telemetry.Started || previous != (Settings.TelemetryProfile, Settings.SessionPassphrase)) Connect();
        UpdatePlanner();
        if (switched || draft.ConfigurationChanged) _ = RefreshMarket(restart: true);
        return warning;
    }

    public ReportTarget[] ReportTargets() => planner.Book.Entries.Select(entry =>
        new ReportTarget(entry.Provider, entry.NativeId(planner.Origin?.Id))).ToArray();

    public void ApplyReports(ReportBatch batch)
    {
        Settings.Apply(batch.Reports, batch.ProviderId);
        ReportsChanged();
    }

    public HistoryViewModel CreateHistory() => new(Settings, markets, ReportsChanged);

    private void ReportsChanged()
    {
        planner.Calculate();
        Save();
        UpdatePlanner();
    }
}
