using System.Text.Json;
using System.Text.Json.Serialization;
using TradeFinder.Telemetry;

namespace TradeFinder.Features.GameTelemetry;

internal sealed record TelemetrySnapshot(string? Name = null, string? Id = null, string? SystemName = null,
    string? Hierarchy = null, long? Balance = null, string? Vehicle = null, string? Travel = null, string? Status = null,
    bool NeedsSetup = false, string? VehicleClass = null, string? VehicleName = null)
{
    internal record Catalog(Dictionary<string, string> LocationNames, Dictionary<string, string> LocationAliases);
    private static readonly Catalog Names = Load();

    private static Catalog Load()
    {
        using var stream = typeof(TelemetrySnapshot).Assembly
            .GetManifestResourceStream("TradeFinder.Features.GameTelemetry.location-names.json")!;
        return JsonSerializer.Deserialize(stream, TelemetryJson.Default.Catalog)!;
    }

    public string Label => Status ?? Name ?? "Waiting for location";
    public string Detail => Balance is long credits ? $"{Label}   ·   {credits:N0} aUEC" : Label;
    public string Overlay => string.Join("\n", new[] { Label, Vehicle, Travel }.Where(s => s != null));

    private static string Resolve(LocationName place)
    {
        var key = Names.LocationAliases.GetValueOrDefault(place.Id, place.Id);
        return Names.LocationNames.GetValueOrDefault(key,
            string.IsNullOrWhiteSpace(place.DisplayName) ? place.Id : place.DisplayName);
    }

    public static TelemetrySnapshot From(TelemetryStreamResponse frame)
    {
        if (frame.Game?.State != GameState.InGame)
            return new(Status: frame.Game?.State switch
            {
                GameState.FrontEnd => "Star Citizen · Main menu",
                GameState.Loading => "Star Citizen · Loading",
                _ => "Waiting for game session"
            });
        if (frame.Actor?.State is not { } actor) return new(Status: "Waiting for player");

        var places = actor.Location?.Hierarchy;
        var local = places?.LastOrDefault(p => p.Id.Length > 0 || !string.IsNullOrWhiteSpace(p.DisplayName));
        var system = places?.FirstOrDefault()?.Id;
        // The system ID is stable across UI languages. The next level may be a star.
        var systemName = system?.EndsWith("SolarSystem", StringComparison.Ordinal) == true
            ? system[..^"SolarSystem".Length] : null;
        var vehicle = frame.Vehicle?.State;
        var vehicleName = string.IsNullOrWhiteSpace(vehicle?.Name) ? vehicle?.ClassName : vehicle.Name;
        var ship = vehicleName;
        if (vehicle?.Flight?.Instruments is { } fuel)
        {
            ship += $"  ·  H₂ {fuel.HydrogenFuel:P0}";
            if (fuel.HasQuantumFuel) ship += $"  ·  QT {fuel.QuantumFuel:P0}";
        }
        var qt = vehicle?.QuantumTravel;
        string? travel = qt?.Destination is { } destination ? $"→ {Resolve(destination)}" : null;
        if (qt is { HasEtaSeconds: true } && float.IsFinite(qt.EtaSeconds) && qt.EtaSeconds >= 0)
            travel = (travel == null ? "" : travel + "  ·  ") + $"ETA {Math.Ceiling(qt.EtaSeconds):0}s";

        return new(local == null ? null : Resolve(local), local?.Id, systemName,
            places == null ? null : string.Join(" → ", places.Select(Resolve)),
            Math.Max(0, actor.UecBalance), ship, travel, VehicleClass: vehicle?.ClassName, VehicleName: vehicleName);
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(TelemetrySnapshot.Catalog))]
[JsonSerializable(typeof(ShipCargo.Catalog), TypeInfoPropertyName = "ShipCatalog")]
internal partial class TelemetryJson : JsonSerializerContext;
