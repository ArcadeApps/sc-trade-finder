namespace TradeFinder;

internal sealed class Planner(Settings settings)
{
    public Settings Settings => settings;
    public Market? Market { get; private set; }
    public TelemetrySnapshot Telemetry { get; private set; } = new(Status: "Waiting for telemetry");
    public bool LiveBudget => settings.UseLiveBalance && Telemetry.Balance.HasValue;
    public decimal Budget => LiveBudget ? Telemetry.Balance!.Value : settings.Budget;
    public bool Simple => settings.FilterMode == "simple";
    public bool Automatic => Simple || settings.LocationMode == "auto";
    public Terminal[] Terminals { get; private set; } = [];
    public Terminal[] Choices { get; private set; } = [];
    public Terminal? Origin { get; private set; }
    public Route[] Ranked { get; private set; } = [];
    public Route? Active { get; private set; }
    private int automaticId;
    private (int, int, int)? selectedRoute;

    public void SetMarket(Market? market)
    {
        Market = market;
        Terminals = market?.AvailableTerminals() ?? [];
        var saved = Terminals.FirstOrDefault(t => t.Id == settings.Origin);
        if (saved != null)
        {
            settings.StarSystem = saved.StarSystemName;
            settings.Orbit = saved.GetOrbit().Key;
        }
        Calculate(true);
    }

    public void Detect(TelemetrySnapshot snapshot)
    {
        var moved = Telemetry.Name != snapshot.Name || Telemetry.SystemName != snapshot.SystemName;
        var budget = Budget;
        if (moved) automaticId = 0;
        Telemetry = snapshot;
        if (moved && Automatic) Calculate();
        else if (budget != Budget) Calculate(true);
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

    public void SelectRoute(Route route)
    {
        selectedRoute = route.Key;
        Active = route;
        if (Simple) Origin = route.Origin;
    }

    public void Calculate(bool keepSelection = false)
    {
        Choices = Automatic
            ? Terminals.Where(t => (Telemetry.SystemName == null ||
                t.StarSystemName.Equals(Telemetry.SystemName, StringComparison.OrdinalIgnoreCase)) &&
                t.Matches(Telemetry.Name)).ToArray()
            : Terminals.Where(t => t.StarSystemName == settings.StarSystem && t.GetOrbit().Key == settings.Orbit).ToArray();
        Origin = Choices.Length == 1 ? Choices[0] :
            Choices.FirstOrDefault(t => t.Id == (Automatic ? automaticId : settings.Origin));
        IEnumerable<int> ids = Simple ? Choices.Select(t => t.Id) : Origin == null ? [] : [Origin.Id];
        Ranked = Market == null ? [] : Routes.Rank(Market, settings.Observations, ids, settings.Cargo,
            Budget, Simple || settings.SameSystem, Simple ? 0 : settings.MinRoi);
        // An implicit recommendation follows the top result as prices change.
        // Only a route explicitly selected in the list should stay pinned.
        Active = keepSelection && selectedRoute != null ? Ranked.FirstOrDefault(r => r.Key == selectedRoute) : null;
        if (Active == null)
        {
            selectedRoute = null;
            Active = Ranked.FirstOrDefault();
        }
        if (Simple) Origin = Active?.Origin ?? Choices.FirstOrDefault();
    }
}
