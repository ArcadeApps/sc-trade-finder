using System.Text.Json;
using System.Text.Json.Serialization;

namespace TradeFinder;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(TelemetrySnapshot.Catalog))]
[JsonSerializable(typeof(double))]
internal partial class AppJson : JsonSerializerContext;

// The cache shares the UEX field names. Web defaults also accept numbers sent as strings.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Market))]
[JsonSerializable(typeof(Market.Response<Terminal>), TypeInfoPropertyName = "TerminalsResponse")]
[JsonSerializable(typeof(Market.Response<Price>), TypeInfoPropertyName = "PricesResponse")]
internal partial class MarketJson : JsonSerializerContext;
