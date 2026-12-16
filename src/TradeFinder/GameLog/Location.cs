using System.Text.Json;
using System.Text.RegularExpressions;

namespace TradeFinder;

public record Location(string? Name = null, string? Raw = null, string? Id = null, string? Time = null,
    string Session = "Unknown", string? Status = null)
{
    public string Label => Status ?? Name ?? "Waiting for a recognized location";
    public string Detail => string.Join("   ·   ", new[] { Name, Session, Time }.Where(x => !string.IsNullOrEmpty(x)));
}

internal sealed class LocationParser
{
    private record Catalog(Dictionary<string, string> LocationNames, Dictionary<string, string> LocationAliases,
        Dictionary<string, string> InventoryLocationKeys);
    private static readonly Catalog Names = Load();
    private static Catalog Load()
    {
        using var stream = typeof(LocationParser).Assembly.GetManifestResourceStream("TradeFinder.GameLog.location-names.json")!;
        return JsonSerializer.Deserialize<Catalog>(stream, JsonSerializerOptions.Web)!;
    }

    private string? player;
    public Location State { get; private set; } = new();

    public void Read(string line)
    {
        if (line.Contains("<Channel Created>") || line.Contains("<Channel Connection Complete>"))
        {
            var identity = Regex.Match(line, "nickname=\"([^\"]+)\"");
            if (identity.Success) player = identity.Groups[1].Value;
        }
        if (line.Contains("<Join PU>")) State = new(Session: "Connecting");
        if (line.Contains("<SystemQuit>") || line.Contains("<Channel Disconnected>") && line.Contains("gamerules=\"SC_Default\""))
            State = State with { Session = "Offline" };

        bool numeric = line.Contains("<Update Inventory Location>");
        if (!numeric && !line.Contains("<RequestLocationInventory>")) return;
        var match = Regex.Match(line, numeric
            ? @"<Update Inventory Location> Player \[([^\]]+)\].*Location \[\d+\] -> \[(\d+)\]"
            : @"<RequestLocationInventory> Player\[([^\]]+)\] requested inventory for Location\[([^\]]+)\]");
        if (!match.Success || player != null && match.Groups[1].Value != player) return;
        var raw = match.Groups[2].Value;
        var key = numeric ? Names.InventoryLocationKeys.GetValueOrDefault(raw) : Names.LocationAliases.GetValueOrDefault(raw, raw);
        if (key == null || !Names.LocationNames.TryGetValue(key, out var name)) return;
        var time = Regex.Match(line, "^<([^>]+)>");
        State = new(name, numeric ? State.Id == raw ? State.Raw : null : raw,
            numeric ? raw : State.Name == name ? State.Id : null, time.Success ? time.Groups[1].Value : null, "Online");
    }
}
