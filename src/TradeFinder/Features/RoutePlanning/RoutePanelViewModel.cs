using System.Windows.Input;
using ReactiveUI;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Shared;

namespace TradeFinder.Features.RoutePlanning;

internal sealed class RoutePanelViewModel : ReactiveObject
{
    private const int RouteLimit = 30;
    internal Planner Planner { get; }
    private Settings Settings => Planner.Settings;
    private bool refreshing;
    private string sourceLabel = "";
    public event Action? SettingsChanged;
    public event Action? RouteSelected;
    public event Action? SetupRequested;

    public RoutePanelViewModel(Planner planner)
    {
        Planner = planner;
        SimpleMode = ReactiveCommand.Create(() => SetMode("simple"));
        AdvancedMode = ReactiveCommand.Create(() => SetMode("advanced"));
        SelectManually = ReactiveCommand.Create(() => { Automatic = false; });
        ResetCargo = ReactiveCommand.Create(() => { Cargo = Planner.Capacity; });
        Setup = ReactiveCommand.Create(() => SetupRequested?.Invoke());
        Refresh();
    }

    public ICommand SimpleMode { get; }
    public ICommand AdvancedMode { get; }
    public ICommand SelectManually { get; }
    public ICommand ResetCargo { get; }
    public ICommand Setup { get; }

    public int CargoColumn => Simple ? 1 : 0;
    public int BudgetColumn => Simple ? 2 : 1;
    public bool Simple => Planner.Simple;
    public bool Automatic
    {
        get => Settings.LocationMode == "auto";
        set { if (value != Automatic) ChangeFilter(() => Settings.LocationMode = value ? "auto" : "manual"); }
    }
    public bool SameSystem
    {
        get => Settings.SameSystem;
        set { if (value != SameSystem) ChangeFilter(() => Settings.SameSystem = value); }
    }
    public bool BetweenTerminals
    {
        get => Settings.BetweenTerminals;
        set { if (value != BetweenTerminals) ChangeFilter(() => Settings.BetweenTerminals = value); }
    }
    public bool BothDirections
    {
        get => Settings.BothDirections;
        set { if (value != BothDirections) ChangeFilter(() => Settings.BothDirections = value); }
    }
    public bool ShowDestination => Planner.BetweenTerminals;
    public string OriginLabel => Planner.BothDirections ? "TERMINAL A" : "BUY TERMINAL";
    public string DestinationLabel => Planner.BothDirections ? "TERMINAL B" : "SELL TERMINAL";
    public string DetectedName => Planner.Telemetry.Label;
    public bool HasShip => Planner.Ship != null;
    public string ShipLabel => Planner.Telemetry.VehicleClass == null ? "LAST SHIP" : "DETECTED SHIP";
    public string? ShipName => Planner.ShipName;
    public CargoModule[] Modules => Planner.Ship?.Modules ?? [];
    public bool HasModules => Modules.Length > 0;
    public CargoModule? Module
    {
        get => Planner.Module;
        set { if (value != null && value != Module) Change(() => Planner.SelectModule(value)); }
    }
    public bool CanResetCargo => Planner.Cargo != Planner.Capacity;
    public string ResetLabel => $"Use {Planner.Capacity:N0} SCU";
    public decimal? Cargo
    {
        get => Planner.Cargo;
        set { if (value != Cargo) Change(() => Planner.SetCargo(value ?? 0)); }
    }
    public string BudgetLabel => Planner.LiveBudget ? "LIVE BALANCE  ·  aUEC" : "BUDGET  ·  aUEC";
    public bool LiveBudget => Planner.LiveBudget;
    public decimal? Budget
    {
        get => Planner.Budget;
        set { if (!LiveBudget && value != Budget) ChangeFilter(() => Settings.Budget = value ?? 0, true); }
    }
    public decimal? Roi
    {
        get => Settings.MinRoi;
        set { if (value != Roi) ChangeFilter(() => Settings.MinRoi = value ?? 0); }
    }

    public LocationViewModel Origin { get; private set; } = null!;
    public LocationViewModel Destination { get; private set; } = null!;
    public Route[] Results { get; private set; } = [];
    public bool HasRoutes => Results.Length > 0;
    public string Count => $"Available routes   {Planner.Ranked.Length:N0}" +
        (Planner.Ranked.Length > RouteLimit ? $"  ·  Top {RouteLimit}" : "");
    public Route? SelectedRoute => Planner.Active;
    public int SelectedIndex
    {
        get => Array.IndexOf(Results, Planner.Active);
        set
        {
            if (refreshing || value < 0 || value >= Results.Length || value == SelectedIndex) return;
            Planner.SelectRoute(Results[value]);
            RefreshTrade();
            RouteSelected?.Invoke();
        }
    }

    public TradeSummary? Trade { get; private set; }
    public EmptyTrade? Empty { get; private set; }

    private void SetMode(string mode) => ChangeFilter(() => Settings.FilterMode = mode);

    private void ChangeFilter(Action change, bool keepSelection = false) => Change(() =>
    {
        change();
        Planner.Calculate(keepSelection);
    });

    private void Change(Action change)
    {
        change();
        Refresh();
        SettingsChanged?.Invoke();
    }

    public void Refresh(string? label = null)
    {
        if (label != null) sourceLabel = label;
        var detected = Planner.Origin ?? Planner.Choices.FirstOrDefault();
        var systems = Planner.Terminals.Select(t => t.StarSystemName).Distinct().Order().ToArray();
        Origin = new(Planner.Terminals, systems,
            Planner.Automatic ? detected?.StarSystemName : Settings.StarSystem,
            Planner.Automatic ? detected?.GetOrbit().Key : Settings.Orbit, Planner.Choices, Planner.Origin,
            Planner.SelectSystem, Planner.SelectOrbit, Planner.SelectTerminal, Change, Planner.Automatic);
        Destination = new(Planner.Terminals, systems, Settings.DestinationSystem, Settings.DestinationOrbit,
            Planner.DestinationChoices, Planner.Destination, Planner.SelectDestinationSystem,
            Planner.SelectDestinationOrbit, Planner.SelectDestination, Change);
        Results = Planner.Ranked.Take(RouteLimit).ToArray();
        UpdateSummary();
        // One planner calculation can change all filters, picker choices and results.
        // ListBox can write its previous selection back when Results is replaced.
        refreshing = true;
        try { this.RaisePropertyChanged(string.Empty); }
        finally { refreshing = false; }
    }

    public void RefreshTrade()
    {
        UpdateSummary();
        this.RaisePropertyChanged(nameof(Trade));
        this.RaisePropertyChanged(nameof(Empty));
        this.RaisePropertyChanged(nameof(SelectedRoute));
        this.RaisePropertyChanged(nameof(SelectedIndex));
    }

    private void UpdateSummary()
    {
        Trade = Planner.Active is { } route ? new(route, route == Planner.Ranked[0]) : null;
        Empty = Trade == null ? EmptyTrade.Describe(Planner, sourceLabel) : null;
    }
}

internal sealed record TradeSummary(Route Route, bool Top)
{
    public string Rank => Top ? "HIGHEST ESTIMATED PROFIT" : "SELECTED ROUTE";
    public string Source => $"{Route.Volume}  ·  {Route.ProviderName}" +
        (Route.Local ? "  ·  Includes your price report" : " market prices");
    public string BuyPrice => $"{Route.Buy:#,0.##} aUEC / SCU";
    public string SellPrice => $"{Route.Sell:#,0.##} aUEC / SCU";
    public string Cost => $"Purchase cost    {Route.Cost:#,0.##} aUEC";
    public string Revenue => $"Sale revenue    {Route.Sell * Route.Quantity:#,0.##} aUEC";
    public string Reports => $"Buy report  {Routes.Age(Route.BuyTime)}      ·      Sell report  {Routes.Age(Route.SellTime)}      ·      " +
        (Route.UnknownStock ? "Stock or demand unknown" : "Within reported stock and demand");
}

internal sealed record EmptyTrade(string Title, string Hint, bool Setup = false, bool Manual = false)
{
    public static EmptyTrade? Describe(Planner planner, string sourceLabel)
    {
        var settings = planner.Settings;
        if (planner.Automatic && planner.Telemetry.Name == null)
        {
            var configured = settings.TelemetryProfile.Length > 0 || settings.SessionPassphrase.Length > 0;
            if (configured && !planner.Telemetry.NeedsSetup) return null;
            return planner.Simple
                ? new("Connect to Star Citizen",
                    "Simple mode uses your live location. Enable Game Telemetry in Star Citizen, then select your attributes.xml profile or enter the in-game passphrase in Settings.", Setup: true)
                : new("Set your starting location",
                    "Enable Game Telemetry in Star Citizen and connect in Settings, or choose a terminal manually.", Setup: true, Manual: true);
        }
        if (planner.Book.Entries.Length == 0)
            return new("Waiting for market data", $"Refresh to load prices and terminals from {sourceLabel}.");
        if (planner.Automatic && planner.Choices.Length == 0)
            return new("No matching trade terminal",
                $"No active provider has an available terminal matching {planner.Telemetry.Name}. " +
                (planner.Simple ? "The planner will check again when your location changes."
                    : "Choose a terminal manually or wait for the next detection."), Manual: !planner.Simple);
        if (planner.Origin == null)
            return new(planner.BothDirections ? "Choose terminal A" : "Choose a buy terminal",
                "Select a star system, orbit and terminal to see profitable routes.");
        if (planner.Cargo == 0)
            return new("No cargo capacity", planner.Ship is { Modules.Length: > 0 }
                ? "Select a cargo module or enter the SCU you can carry."
                : "Enter the SCU you can carry or switch to a ship with cargo space.");
        if (planner.BetweenTerminals && planner.Destination == null)
            return new(planner.BothDirections ? "Choose terminal B" : "Choose a sell terminal",
                "Choose a system, orbit and terminal in the second row to compare commodities.");
        if (planner.Origin.Id == planner.Destination?.Id)
            return new("Choose two different terminals", "Both selections point to the same terminal.");
        if (planner.BetweenTerminals)
            return new("No profitable trades", "Check your cargo, budget and minimum ROI, or choose another terminal.");
        return new("No profitable routes", "Check your cargo space and budget, or adjust the filters to see more destinations.");
    }
}
