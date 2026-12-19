using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace TradeFinder;

public sealed record Terminal(int Id, string Name, string StarSystemName, int IsAvailable = 1,
    int IsAvailableLive = 1, string? PlanetName = null, int? IdPlanet = null, string? OrbitName = null,
    int? IdOrbit = null, string? MoonName = null, string? CityName = null, string? SpaceStationName = null,
    string? OutpostName = null, string? Displayname = null)
{
    [JsonIgnore] public bool Available => IsAvailable == 1 && IsAvailableLive == 1;
    public override string ToString() => string.IsNullOrEmpty(MoonName) ? Name : $"{Name} · {MoonName}";

    public Orbit GetOrbit()
    {
        bool parent = !string.IsNullOrEmpty(PlanetName) &&
            Regex.IsMatch(OrbitName ?? "", @"lagrange\s+point", RegexOptions.IgnoreCase);
        var name = parent ? PlanetName! : OrbitName ?? PlanetName ?? "Unspecified orbit";
        var id = parent ? IdPlanet : IdOrbit;
        var key = new JsonArray(StarSystemName, id is > 0 ? id.Value : name);
        return new(key.ToJsonString(), name);
    }

    public static string Normalize(string value) => Regex.Replace(value.ToLowerInvariant(), "[^a-z0-9]", "");
    public bool Matches(string? location)
    {
        if (string.IsNullOrWhiteSpace(location)) return false;
        string key = Normalize(location);
        return new[] { CityName, SpaceStationName, OutpostName, Displayname, Name }
            .Any(s => !string.IsNullOrEmpty(s) && Normalize(s) == key);
    }
}

public record Orbit(string Key, string Name)
{
    public override string ToString() => Name;
}

public record Price(int IdTerminal, int IdCommodity, string CommodityName, decimal PriceBuy, decimal PriceSell,
    decimal? ScuBuy = null, decimal? ScuSell = null, long DateModified = 0);

public record Market(Terminal[] Terminals, Price[] Prices, [property: JsonPropertyName("fetchedAt")] long FetchedAt)
{
    public Terminal[] AvailableTerminals() => Terminals.Where(t => t.Available).OrderBy(t => t.Name).ToArray();
    public Dictionary<int, string> Catalog() => Prices.DistinctBy(p => p.IdCommodity)
        .ToDictionary(p => p.IdCommodity, p => p.CommodityName);

    public Market Validate()
    {
        if (Terminals is not { Length: > 0 } || Prices is not { Length: > 0 })
            throw new InvalidDataException("Expected a non-empty list of terminals and prices.");

        HashSet<int> ids = [];
        foreach (var t in Terminals)
            if (t == null || t.Id <= 0 || !ids.Add(t.Id) || string.IsNullOrWhiteSpace(t.Name) ||
                string.IsNullOrWhiteSpace(t.StarSystemName))
                throw new InvalidDataException("Missing terminal details or duplicate terminal ID.");

        // Keep division by small prices and multiplication by full cargo within decimal range.
        static bool ValidPrice(decimal value) => value is 0 or >= 0.000000001m and <= 1_000_000_000_000;
        Dictionary<int, string> names = [];
        HashSet<(int, int)> pairs = [];
        foreach (var p in Prices)
        {
            if (p == null || !ids.Contains(p.IdTerminal) || p.IdCommodity <= 0 ||
                !pairs.Add((p.IdTerminal, p.IdCommodity)) || string.IsNullOrWhiteSpace(p.CommodityName) ||
                names.TryGetValue(p.IdCommodity, out var name) && name != p.CommodityName ||
                !ValidPrice(p.PriceBuy) || !ValidPrice(p.PriceSell) || p.PriceBuy == 0 && p.PriceSell == 0 ||
                p.DateModified is < 0 or > 253402300799)
                throw new InvalidDataException("Invalid price, duplicate listing or inconsistent terminal or commodity ID.");
            names[p.IdCommodity] = p.CommodityName;
        }
        return this;
    }
}
