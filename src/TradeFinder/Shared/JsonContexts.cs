using System.Text.Json;
using System.Text.Json.Serialization;

namespace TradeFinder.Shared;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(double))]
internal partial class AppJson : JsonSerializerContext;

// The cache shares the UEX field names. Web defaults also accept numbers sent as strings.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Market))]
internal partial class MarketJson : JsonSerializerContext;
