using System.Text.Json.Serialization;

namespace TradeFinder.Shared;

public record Observation(int TerminalId, int CommodityId, string Side, decimal Price, long ObservedAt)
{
    [JsonIgnore] public (int, int, string) Key => (TerminalId, CommodityId, Side);
}
