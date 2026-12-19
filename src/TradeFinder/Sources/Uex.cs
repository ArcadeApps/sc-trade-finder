using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;

namespace TradeFinder;

internal sealed class Uex : IMarketPlugin
{
    public string Id => MarketSource.DefaultId;
    public string Name => "UEX";
    public Uri Website => new("https://uexcorp.space");

    internal record Response<T>(string Status, T[] Data);
    private static readonly HttpClient Client = new()
    {
        BaseAddress = new("https://api.uexcorp.uk/2.0/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    private static async Task<T[]> Fetch<T>(string resource, JsonTypeInfo<Response<T>> responseType, CancellationToken token)
    {
        var result = await Client.GetFromJsonAsync(resource, responseType, token);
        if (result is not { Status: "ok", Data.Length: > 0 })
            throw new InvalidDataException("UEX returned an incomplete market.");
        return result.Data;
    }

    public async Task<Market> DownloadAsync(IReadOnlyDictionary<string, string> configuration, CancellationToken token)
    {
        var terminals = Fetch("terminals?type=commodity", MarketJson.Default.TerminalsResponse, token);
        var prices = Fetch("commodities_prices_all", MarketJson.Default.PricesResponse, token);
        await Task.WhenAll(terminals, prices);
        return new(await terminals, await prices, 0);
    }
}
