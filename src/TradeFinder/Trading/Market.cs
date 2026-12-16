using System.Net.Http.Json;
using System.Text.Json;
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
        return new(JsonSerializer.Serialize(new object[] { StarSystemName, id is > 0 ? id : name }), name);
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

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private record Response<T>(string Status, T[] Data);
    private static readonly HttpClient Client = new()
    {
        BaseAddress = new("https://api.uexcorp.uk/2.0/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    private static async Task<T[]> Fetch<T>(string resource, CancellationToken token)
    {
        var result = await Client.GetFromJsonAsync<Response<T>>(resource, Json, token);
        if (result is not { Status: "ok", Data.Length: > 0 })
            throw new InvalidDataException("UEX returned an incomplete market.");
        return result.Data;
    }

    public static async Task<Market> Download(CancellationToken token)
    {
        var terminals = Fetch<Terminal>("terminals?type=commodity", token);
        var prices = Fetch<Price>("commodities_prices_all", token);
        await Task.WhenAll(terminals, prices);
        return new(await terminals, await prices, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }
}
