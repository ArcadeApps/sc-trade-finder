using System.Text.Json;

namespace TradeFinder.Features.GameTelemetry;

internal sealed record CargoModule(string Name, int Capacity)
{
    public override string ToString() => $"{Name}  ·  {Capacity:N0} SCU";
}

internal sealed record ShipCargo(string ClassName, int Capacity, CargoModule[] Modules)
{
    internal record Catalog(Dictionary<string, int> Capacities, Dictionary<string, Dictionary<string, int>> Modules);
    private static readonly Dictionary<string, ShipCargo> Ships = Load();

    public static ShipCargo? Find(string? className) => className == null ? null : Ships.GetValueOrDefault(className);

    private static Dictionary<string, ShipCargo> Load()
    {
        using var stream = typeof(ShipCargo).Assembly
            .GetManifestResourceStream("TradeFinder.Features.GameTelemetry.ship-cargo.json")!;
        var catalog = JsonSerializer.Deserialize(stream, TelemetryJson.Default.ShipCatalog)!;
        var ships = new Dictionary<string, ShipCargo>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, capacity) in catalog.Capacities)
        {
            var modules = catalog.Modules.GetValueOrDefault(id)?.Select(m => new CargoModule(m.Key, m.Value)).ToArray();
            ships.Add(id, new(id, capacity, modules ?? []));
        }
        return ships;
    }
}
