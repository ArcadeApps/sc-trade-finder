using Avalonia;
using Avalonia.Controls;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Shared;

namespace TradeFinder.Features.RoutePlanning;

public partial class RoutePanel : UserControl
{
    private readonly Planner planner;
    private readonly Settings settings;
    private bool updating;
    internal event Action? SettingsChanged;
    internal event Action? RouteSelected;
    internal event Action? SetupRequested;

    public RoutePanel() : this(new Planner(new Settings())) { }

    internal RoutePanel(Planner planner)
    {
        this.planner = planner;
        settings = planner.Settings;
        InitializeComponent();
        Setup.Click += (_, _) => SetupRequested?.Invoke();
        Cargo.Value = planner.Cargo;
        Budget.Value = settings.Budget;
        Roi.Value = settings.MinRoi;
        Automatic.IsChecked = settings.LocationMode == "auto";
        SameSystem.IsChecked = settings.SameSystem;
        BetweenTerminals.IsChecked = settings.BetweenTerminals;
        BothDirections.IsChecked = settings.BothDirections;
        Simple.Click += (_, _) => ChangeSettings(() => settings.FilterMode = "simple");
        Advanced.Click += (_, _) => ChangeSettings(() => settings.FilterMode = "advanced");
        Manual.Click += (_, _) => Automatic.IsChecked = false;
        Automatic.IsCheckedChanged += (_, _) => ChangeSettings(() =>
            settings.LocationMode = Automatic.IsChecked == true ? "auto" : "manual");
        SameSystem.IsCheckedChanged += (_, _) => ChangeSettings(() =>
            settings.SameSystem = SameSystem.IsChecked == true);
        BetweenTerminals.IsCheckedChanged += (_, _) => ChangeSettings(() =>
            settings.BetweenTerminals = BetweenTerminals.IsChecked == true);
        BothDirections.IsCheckedChanged += (_, _) => ChangeSettings(() =>
            settings.BothDirections = BothDirections.IsChecked == true);
        ConnectLocation(Systems, Orbits, Terminals, planner.SelectSystem, planner.SelectOrbit, planner.SelectTerminal);
        ConnectLocation(DestinationSystems, DestinationOrbits, DestinationTerminals,
            planner.SelectDestinationSystem, planner.SelectDestinationOrbit, planner.SelectDestination);
        ShipModule.SelectionChanged += (_, _) =>
        {
            if (ShipModule.SelectedItem is CargoModule module) Change(() => planner.SelectModule(module));
        };
        ResetCargo.Click += (_, _) => Change(() => planner.SetCargo(planner.Capacity));
        Cargo.ValueChanged += (_, _) => Change(() => planner.SetCargo(Cargo.Value ?? 0));
        Budget.ValueChanged += (_, _) =>
        {
            if (!planner.LiveBudget) ChangeSettings(() => settings.Budget = Budget.Value ?? 0, keepSelection: true);
        };
        Roi.ValueChanged += (_, _) => ChangeSettings(() => settings.MinRoi = Roi.Value ?? 0);

        RouteList.SelectionChanged += (_, _) =>
        {
            if (updating || RouteList.SelectedItem is not Route route) return;
            planner.SelectRoute(route);
            RouteSelected?.Invoke();
        };
    }

    private void ConnectLocation(ComboBox systems, ComboBox orbits, ComboBox terminals,
        Action<string> selectSystem, Action<string> selectOrbit, Action<int> selectTerminal)
    {
        systems.SelectionChanged += (_, _) =>
        {
            if (systems.SelectedItem is string system) Change(() => selectSystem(system));
        };
        orbits.SelectionChanged += (_, _) =>
        {
            if (orbits.SelectedItem is Orbit orbit) Change(() => selectOrbit(orbit.Key));
        };
        terminals.SelectionChanged += (_, _) =>
        {
            if (terminals.SelectedItem is Terminal terminal) Change(() => selectTerminal(terminal.Id));
        };
    }

    private void ChangeSettings(Action change, bool keepSelection = false) => Change(() =>
    {
        change();
        planner.Calculate(keepSelection);
    });

    private void Change(Action change)
    {
        if (updating) return;
        updating = true;
        try { change(); }
        finally { updating = false; }
        SettingsChanged?.Invoke();
    }

    internal void Render()
    {
        updating = true;
        try
        {
            var simple = planner.Simple;
            var auto = planner.Automatic;
            Simple.Classes.Set("Primary", simple);
            Simple.Classes.Set("Ghost", !simple);
            Advanced.Classes.Set("Primary", !simple);
            Advanced.Classes.Set("Ghost", simple);
            LocationRow.IsVisible = Options.IsVisible = RoiField.IsVisible = !simple;
            Detected.IsVisible = simple;
            Grid.SetColumn(CargoField, simple ? 1 : 0);
            Grid.SetColumn(BudgetField, simple ? 2 : 1);
            DetectedName.Text = planner.Telemetry.Label;
            ShipRow.IsVisible = planner.Ship != null;
            ShipLabel.Text = planner.Telemetry.VehicleClass == null ? "LAST SHIP" : "DETECTED SHIP";
            ShipName.Text = planner.ShipName;
            ModuleLabel.IsVisible = ShipModule.IsVisible = planner.Ship is { Modules.Length: > 0 };
            ShipModule.ItemsSource = planner.Ship?.Modules;
            ShipModule.SelectedItem = planner.Module;
            ResetCargo.IsVisible = planner.Cargo != planner.Capacity;
            ResetCargo.Content = $"Use {planner.Capacity:N0} SCU";
            if (Cargo.Value != planner.Cargo) Cargo.Value = planner.Cargo;
            BudgetLabel.Text = planner.LiveBudget ? "LIVE BALANCE  ·  aUEC" : "BUDGET  ·  aUEC";
            Budget.IsEnabled = !planner.LiveBudget;
            if (Budget.Value != planner.Budget) Budget.Value = planner.Budget;
            SameSystem.IsVisible = !planner.BetweenTerminals;
            DestinationRow.IsVisible = BothDirections.IsVisible = planner.BetweenTerminals;
            OriginLabel.Text = planner.BothDirections ? "TERMINAL A" : "BUY TERMINAL";
            DestinationLabel.Text = planner.BothDirections ? "TERMINAL B" : "SELL TERMINAL";
            var detected = planner.Origin ?? planner.Choices.FirstOrDefault();
            RenderLocation(Systems, Orbits, Terminals,
                auto ? detected?.StarSystemName : settings.StarSystem,
                auto ? detected?.GetOrbit().Key : settings.Orbit, planner.Choices, planner.Origin, auto);
            if (planner.BetweenTerminals)
                RenderLocation(DestinationSystems, DestinationOrbits, DestinationTerminals,
                    settings.DestinationSystem, settings.DestinationOrbit, planner.DestinationChoices, planner.Destination);
            Count.Text = $"Available routes   {planner.Ranked.Length:N0}";
            Table.IsVisible = planner.Ranked.Length > 0;
            const int routeLimit = 30;
            RouteList.ItemsSource = planner.Ranked.Take(routeLimit).ToArray();
            RouteList.SelectedItem = planner.Active;
            if (planner.Ranked.Length > routeLimit) Count.Text += $"  ·  Top {routeLimit}";
        }
        finally { updating = false; }
    }

    private void RenderLocation(ComboBox systems, ComboBox orbits, ComboBox terminals,
        string? system, string? orbit, Terminal[] choices, Terminal? selected, bool automatic = false)
    {
        systems.ItemsSource = planner.Terminals.Select(t => t.StarSystemName).Distinct().Order().ToArray();
        systems.SelectedItem = system;
        systems.IsEnabled = !automatic;
        var available = planner.Terminals.Where(t => t.StarSystemName == system)
            .Select(t => t.GetOrbit()).DistinctBy(o => o.Key).OrderBy(o => o.Name).ToArray();
        orbits.ItemsSource = available;
        orbits.SelectedItem = available.FirstOrDefault(o => o.Key == orbit);
        orbits.IsEnabled = !automatic && available.Length > 0;
        terminals.ItemsSource = choices;
        terminals.SelectedItem = selected;
        terminals.IsEnabled = choices.Length > 1 || (choices.Length == 1 && selected == null);
    }

    internal void ShowTrade(string sourceLabel)
    {
        var route = planner.Active;
        Recommendation.IsVisible = route != null;
        if (route == null)
        {
            ShowEmptyTrade(sourceLabel);
            return;
        }
        EmptyCard.IsVisible = false;
        Rank.Text = route == planner.Ranked[0] ? "HIGHEST ESTIMATED PROFIT" : "SELECTED ROUTE";
        Commodity.Text = route.Commodity;
        Source.Text = $"{route.Volume}  ·  {route.ProviderName}" + (route.Local ? "  ·  Includes your price report" : " market prices");
        BuyAt.Text = route.Origin.Name;
        SellAt.Text = route.Destination.Name;
        BuyPrice.Text = $"{route.Buy:#,0.##} aUEC / SCU";
        SellPrice.Text = $"{route.Sell:#,0.##} aUEC / SCU";
        Profit.Text = route.Earnings;
        MarginValue.Text = route.Return;
        Cost.Text = $"Purchase cost    {route.Cost:#,0.##} aUEC";
        Revenue.Text = $"Sale revenue    {route.Sell * route.Quantity:#,0.##} aUEC";
        Reports.Text = $"Buy report  {Routes.Age(route.BuyTime)}      ·      Sell report  {Routes.Age(route.SellTime)}      ·      " +
            (route.UnknownStock ? "Stock or demand unknown" : "Within reported stock and demand");
    }

    private void ShowEmptyTrade(string sourceLabel)
    {
        var waitingForLocation = planner.Automatic && planner.Telemetry.Name == null;
        var telemetryConfigured = settings.TelemetryProfile.Length > 0 || settings.SessionPassphrase.Length > 0;
        var showSetup = waitingForLocation && (!telemetryConfigured || planner.Telemetry.NeedsSetup);
        var noMatch = planner.Automatic && !waitingForLocation && planner.Book.Entries.Length > 0 && planner.Choices.Length == 0;
        EmptyCard.IsVisible = !waitingForLocation || showSetup;
        Setup.IsVisible = showSetup;
        Manual.IsVisible = !planner.Simple && (showSetup || noMatch);
        if (!EmptyCard.IsVisible) return;

        if (waitingForLocation)
        {
            EmptyTitle.Text = planner.Simple ? "Connect to Star Citizen" : "Set your starting location";
            EmptyHint.Text = planner.Simple
                ? "Simple mode uses your live location. Enable Game Telemetry in Star Citizen, then select your attributes.xml profile or enter the in-game passphrase in Settings."
                : "Enable Game Telemetry in Star Citizen and connect in Settings, or choose a terminal manually.";
        }
        else if (planner.Book.Entries.Length == 0)
        {
            EmptyTitle.Text = "Waiting for market data";
            EmptyHint.Text = $"Refresh to load prices and terminals from {sourceLabel}.";
        }
        else if (noMatch)
        {
            EmptyTitle.Text = "No matching trade terminal";
            EmptyHint.Text = $"No active provider has an available terminal matching {planner.Telemetry.Name}. " +
                (planner.Simple ? "The planner will check again when your location changes."
                    : "Choose a terminal manually or wait for the next detection.");
        }
        else (EmptyTitle.Text, EmptyHint.Text) = NoRouteMessage();
    }

    private (string Title, string Hint) NoRouteMessage()
    {
        if (planner.Origin == null)
            return (planner.BothDirections ? "Choose terminal A" : "Choose a buy terminal",
                "Select a star system, orbit and terminal to see profitable routes.");
        if (planner.Cargo == 0)
            return ("No cargo capacity", ShipModule.IsVisible
                ? "Select a cargo module or enter the SCU you can carry."
                : "Enter the SCU you can carry or switch to a ship with cargo space.");
        if (planner.BetweenTerminals && planner.Destination == null)
            return (planner.BothDirections ? "Choose terminal B" : "Choose a sell terminal",
                "Choose a system, orbit and terminal in the second row to compare commodities.");
        if (planner.Origin.Id == planner.Destination?.Id)
            return ("Choose two different terminals", "Both selections point to the same terminal.");
        if (planner.BetweenTerminals)
            return ("No profitable trades", "Check your cargo, budget and minimum ROI, or choose another terminal.");
        return ("No profitable routes", "Check your cargo space and budget, or adjust the filters to see more destinations.");
    }

    internal void LayoutSummary(double width)
    {
        bool narrow = width < 820 || settings.Scale("profit") > 145;
        bool spinners = width >= 820 && settings.Scale("body") < 150;
        Cargo.ShowButtonSpinner = Budget.ShowButtonSpinner = Roi.ShowButtonSpinner = spinners;
        TableHint.IsVisible = !narrow;
        Grid.SetColumnSpan(Journey, narrow ? 2 : 1);
        Grid.SetColumn(ProfitPanel, narrow ? 0 : 1);
        Grid.SetColumnSpan(ProfitPanel, narrow ? 2 : 1);
        Grid.SetRow(ProfitPanel, narrow ? 1 : 0);
        ProfitPanel.Margin = new Thickness(0, narrow ? 16 : 0, 0, 0);
    }
}
