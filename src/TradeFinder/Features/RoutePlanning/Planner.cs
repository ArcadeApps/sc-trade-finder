using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;

namespace TradeFinder.Features.RoutePlanning;

internal sealed class Planner(Settings settings)
{
    public Settings Settings => settings;
    public MarketBook Book { get; private set; } = new([], settings);
    public TelemetrySnapshot Telemetry { get; private set; } = new(Status: "Waiting for telemetry");
    public bool LiveBudget => settings.UseLiveBalance && Telemetry.Balance.HasValue;
    public decimal Budget => LiveBudget ? Telemetry.Balance!.Value : settings.Budget;
    public ShipCargo? Ship { get; private set; }
    public string? ShipName { get; private set; }
    public CargoModule? Module { get; private set; }
    public decimal Capacity => Module?.Capacity ?? Ship?.Capacity ?? settings.Cargo;
    public decimal Cargo => cargoOverride ?? Capacity;
    public bool Simple => settings.FilterMode == "simple";
    public bool Automatic => Simple || settings.LocationMode == "auto";
    public bool BetweenTerminals => !Simple && settings.BetweenTerminals;
    public bool BothDirections => BetweenTerminals && settings.BothDirections;
    public Terminal[] Terminals { get; private set; } = [];
    public Terminal[] Choices { get; private set; } = [];
    public Terminal? Origin { get; private set; }
    public Terminal[] DestinationChoices { get; private set; } = [];
    public Terminal? Destination { get; private set; }
    public Route[] Ranked { get; private set; } = [];
    public Route? Active { get; private set; }
    private decimal? cargoOverride;
    private int automaticId;
    private (string, (int, int, int))? selectedRoute;

    public void SetMarket(Market? market) =>
        SetMarkets(market == null ? [] : [new(settings.SourceId, "", market)]);

    public void SetMarkets(IEnumerable<ProviderMarket> markets, bool reset = false)
    {
        if (reset)
        {
            automaticId = 0;
            selectedRoute = null;
        }
        Book = new(markets, settings);
        Terminals = Book.Terminals;
        settings.Origin = Book.ResolveId(settings.Origin);
        settings.Destination = Book.ResolveId(settings.Destination);
        automaticId = Book.ResolveId(automaticId);
        if (selectedRoute is { } selected)
        {
            var (source, (from, commodity, to)) = selected;
            selectedRoute = (source, (Book.ResolveId(from), commodity, Book.ResolveId(to)));
        }
        if (Terminals.FirstOrDefault(t => t.Id == settings.Origin) is { } origin)
        {
            settings.StarSystem = origin.StarSystemName;
            settings.Orbit = origin.GetOrbit().Key;
        }
        if (Terminals.FirstOrDefault(t => t.Id == settings.Destination) is { } destination)
        {
            settings.DestinationSystem = destination.StarSystemName;
            settings.DestinationOrbit = destination.GetOrbit().Key;
        }
        Calculate(true);
    }

    public void Detect(TelemetrySnapshot snapshot)
    {
        var moved = Telemetry.Name != snapshot.Name || Telemetry.SystemName != snapshot.SystemName;
        var budget = Budget;
        var cargo = Cargo;
        DetectShip(snapshot);
        if (moved) automaticId = 0;
        Telemetry = snapshot;
        if (moved && Automatic) Calculate();
        else if (budget != Budget || cargo != Cargo) Calculate(true);
    }

    private void DetectShip(TelemetrySnapshot snapshot)
    {
        // A player on foot at a terminal still plans for the ship they just left.
        if (snapshot.Status == null && snapshot.VehicleClass == null) return;
        var ship = ShipCargo.Find(snapshot.VehicleClass);
        ShipName = ship == null ? null : snapshot.VehicleName ?? ship.ClassName;
        if (Ship == ship) return;

        Ship = ship;
        cargoOverride = null;
        var saved = ship == null ? null : settings.ShipModules.GetValueOrDefault(ship.ClassName);
        Module = ship?.Modules.FirstOrDefault(m => m.Name == saved);
    }

    public void SelectModule(CargoModule module)
    {
        if (Ship == null || !Ship.Modules.Contains(module)) return;
        settings.ShipModules[Ship.ClassName] = module.Name;
        Module = module;
        cargoOverride = null;
        Calculate(true);
    }

    public void SetCargo(decimal value)
    {
        if (Ship == null) settings.Cargo = value;
        else cargoOverride = value == Capacity ? null : value;
        Calculate(true);
    }

    public void SelectSystem(string system)
    {
        settings.StarSystem = system;
        SelectOrbit("");
    }

    public void SelectOrbit(string key)
    {
        settings.Orbit = key;
        settings.Origin = 0;
        Calculate();
    }

    public void SelectTerminal(int id)
    {
        if (Automatic) automaticId = id;
        else settings.Origin = id;
        Calculate();
    }

    public void SelectDestinationSystem(string system)
    {
        settings.DestinationSystem = system;
        SelectDestinationOrbit("");
    }

    public void SelectDestinationOrbit(string key)
    {
        settings.DestinationOrbit = key;
        SelectDestination(0);
    }

    public void SelectDestination(int id)
    {
        settings.Destination = id;
        Calculate();
    }

    public void SelectRoute(Route route)
    {
        selectedRoute = (route.ProviderId, route.Key);
        Active = route;
        if (Simple) Origin = route.Origin;
    }

    private Terminal[] InOrbit(string system, string orbit) =>
        Terminals.Where(t => t.StarSystemName == system && t.GetOrbit().Key == orbit).ToArray();

    private static Terminal? Resolve(Terminal[] choices, int id, bool automatic = false) =>
        choices.Length == 1 && (automatic || id == 0) ? choices[0] : choices.FirstOrDefault(t => t.Id == id);

    private Route[] FindRoutes()
    {
        if (Simple)
            return Book.Rank(settings, Cargo, Budget, Choices.Select(t => t.Id), true);
        if (Origin == null) return [];
        if (!BetweenTerminals)
            return Book.Rank(settings, Cargo, Budget, [Origin.Id], settings.SameSystem, settings.MinRoi);
        if (Destination == null || Origin.Id == Destination.Id) return [];

        int[] pair = [Origin.Id, Destination.Id];
        return Book.Rank(settings, Cargo, Budget, BothDirections ? pair : [Origin.Id],
            false, settings.MinRoi, BothDirections ? pair : [Destination.Id]);
    }

    public void Calculate(bool keepSelection = false)
    {
        Choices = Automatic ? Book.Match(Telemetry) : InOrbit(settings.StarSystem, settings.Orbit);
        Origin = Resolve(Choices, Automatic ? automaticId : settings.Origin, Automatic);
        DestinationChoices = BetweenTerminals ? InOrbit(settings.DestinationSystem, settings.DestinationOrbit) : [];
        Destination = Resolve(DestinationChoices, settings.Destination);
        // Keep a single-terminal orbit pinned to that terminal across market refreshes.
        if (!Automatic && Origin != null) settings.Origin = Origin.Id;
        if (Destination != null) settings.Destination = Destination.Id;
        Ranked = FindRoutes();
        // An implicit recommendation follows the top result as prices change.
        // Only a route explicitly selected in the list should stay pinned.
        Active = keepSelection && selectedRoute != null ? Ranked.FirstOrDefault(r => (r.ProviderId, r.Key) == selectedRoute) : null;
        if (Active == null)
        {
            selectedRoute = null;
            Active = Ranked.FirstOrDefault();
        }
        if (Simple) Origin = Active?.Origin ?? Choices.FirstOrDefault();
    }
}
