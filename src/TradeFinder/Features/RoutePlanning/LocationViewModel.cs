namespace TradeFinder.Features.RoutePlanning;

// The planner rebuilds both pickers together after any selection. Ignore transient
// nulls while Avalonia replaces an ItemsSource and restores the selected item.
internal sealed class LocationViewModel(Terminal[] terminals, string[] systems, string? system, string? orbit,
    Terminal[] choices, Terminal? terminal, Action<string> selectSystem, Action<string> selectOrbit,
    Action<int> selectTerminal, Action<Action> change, bool automatic = false)
{
    public string[] Systems => systems;
    public Orbit[] Orbits { get; } = terminals.Where(t => t.StarSystemName == system)
        .Select(t => t.GetOrbit()).DistinctBy(o => o.Key).OrderBy(o => o.Name).ToArray();
    public Terminal[] Terminals => choices;
    public bool CanSelectSystem => !automatic;
    public bool CanSelectOrbit => !automatic && Orbits.Length > 0;
    public bool CanSelectTerminal => choices.Length > 1 || (choices.Length == 1 && terminal == null);

    public string? System
    {
        get => system;
        set { if (value != null && value != system) change(() => selectSystem(value)); }
    }
    public Orbit? Orbit
    {
        get => Orbits.FirstOrDefault(o => o.Key == orbit);
        set { if (value != null && value.Key != orbit) change(() => selectOrbit(value.Key)); }
    }
    public Terminal? Terminal
    {
        get => terminal;
        set { if (value != null && value != terminal) change(() => selectTerminal(value.Id)); }
    }
}
