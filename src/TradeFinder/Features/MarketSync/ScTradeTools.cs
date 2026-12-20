using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TradeFinder.Features.MarketSync;

internal sealed class ScTradeTools : IMarketPlugin
{
    public const string Id = "sc-trade-tools";
    string IMarketPlugin.Id => Id;
    public string Name => "sc-trade.tools";
    public Uri Website => new("https://sc-trade.tools");
    public IReadOnlyList<PluginField> Fields => [new("token", "API token", Secret: true,
        Help: "Required for commodity transactions. Leave blank to use cached prices.")];
    public Task<Market> DownloadAsync(IReadOnlyDictionary<string, string> configuration, CancellationToken token) =>
        Download(configuration.GetValueOrDefault("token", ""), token);

    // Never forward the custom token header to a redirect target.
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    internal record Transaction(string Location, string Shop, string Action, string ItemName,
        decimal Price, int ItemQuantityInScu, int? QuantityInScu, int? MaxQuantityInScu);
    internal record PageInfo(int Number, int TotalPages, int TotalElements);
    internal record Transactions(Transaction[] Content, PageInfo Page);

    public static async Task<Market> Download(string apiToken, CancellationToken token, HttpClient? client = null)
    {
        if (string.IsNullOrWhiteSpace(apiToken) || apiToken.Any(c => c is < '!' or > '~'))
            throw new InvalidOperationException("Enter a valid API token in Settings → Plugins → sc-trade.tools.");

        List<Transaction> rows = [];
        PageInfo? first = null;
        for (int page = 0; ; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://sc-trade.tools/api/commodity/transactions?page={page}");
            request.Headers.Add("token", apiToken);
            using var response = await (client ?? Client).SendAsync(request, token);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new InvalidOperationException("Access denied. Check your API token in Settings → Plugins → sc-trade.tools.");
            response.EnsureSuccessStatusCode();
            var data = await response.Content.ReadFromJsonAsync(ScTradeJson.Default.Transactions, token);
            if (data is not { Content.Length: > 0, Page.TotalPages: > 0 } || data.Page.Number != page ||
                first != null && (data.Page.TotalPages != first.TotalPages || data.Page.TotalElements != first.TotalElements))
                throw new InvalidDataException("Received incomplete or inconsistent transaction pages.");
            first ??= data.Page;
            rows.AddRange(data.Content);
            if (page + 1 == first.TotalPages) break;
            if (rows.Count >= first.TotalElements) throw new InvalidDataException("Invalid transaction count.");
        }
        if (rows.Count != first.TotalElements) throw new InvalidDataException("Incomplete transaction list.");
        return Convert(rows);
    }

    // IDs must survive reordering and additions to the catalog across launches.
    private static int StableId(string key) =>
        BinaryPrimitives.ReadInt32BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(key))) & int.MaxValue;

    private static Market Convert(List<Transaction> rows)
    {
        Dictionary<string, Terminal> terminals = [];
        Dictionary<string, int> commodities = [];
        Dictionary<(int, int), Price> prices = [];
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Location) || string.IsNullOrWhiteSpace(row.Shop) ||
                string.IsNullOrWhiteSpace(row.ItemName) || row.ItemQuantityInScu <= 0 || row.Price < 0)
                throw new InvalidDataException("Invalid commodity transaction.");

            var key = $"{row.Location} > {row.Shop}";
            if (!terminals.TryGetValue(key, out var terminal))
            {
                var parts = row.Location.Split('>', StringSplitOptions.TrimEntries);
                var name = parts.Length > 2 ? $"{row.Shop} ({parts[^1]})" : row.Shop;
                terminal = new(StableId(key), name, parts[0], OrbitName: parts.Length > 1 ? parts[1] : row.Shop,
                    Displayname: row.Shop, OutpostName: parts.Length > 1 ? parts[^1] : null);
                terminals.Add(key, terminal);
            }
            if (!commodities.TryGetValue(row.ItemName, out int id))
                commodities.Add(row.ItemName, id = StableId(row.ItemName));

            var pair = (terminal.Id, id);
            if (!prices.TryGetValue(pair, out var price))
                price = new(terminal.Id, id, row.ItemName, 0, 0);
            var unit = row.Price / row.ItemQuantityInScu;
            // Actions are from the shop's perspective. Its free capacity is player sell demand.
            int? stock = row.QuantityInScu >= 0 ? row.QuantityInScu : null;
            int? demand = row.MaxQuantityInScu is >= 0 && stock.HasValue
                ? Math.Max(0, row.MaxQuantityInScu.Value - stock.Value) : null;
            prices[pair] = row.Action switch
            {
                "SELLS" => price with { PriceBuy = unit, ScuBuy = stock },
                "BUYS" => price with { PriceSell = unit, ScuSell = demand },
                _ => throw new InvalidDataException("Unrecognized transaction action.")
            };
        }
        if (commodities.Values.Distinct().Count() != commodities.Count)
            throw new InvalidDataException("Conflicting commodity IDs.");
        return new(terminals.Values.ToArray(), prices.Values.ToArray(), 0);
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ScTradeTools.Transactions))]
internal partial class ScTradeJson : JsonSerializerContext;
