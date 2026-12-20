using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;

namespace TradeFinder.Features.RoutePlanning;

// The pickers share a location list. All pricing, local reports and commodity IDs
// stay in the provider's original market, including when two locations match.
internal sealed class MarketBook
{
    internal sealed record Entry(ProviderMarket Provider, Dictionary<int, Terminal> Locations)
    {
        public int NativeId(int? displayId) =>
            Locations.FirstOrDefault(pair => pair.Value.Id == displayId).Key;
    }

    // A secondary provider can finish first. Its selection must survive when
    // another provider later supplies the same terminal under a different ID.
    private readonly Dictionary<int, int> aliases = [];
    public int ResolveId(int id) => aliases.GetValueOrDefault(id, id);

    public Entry[] Entries { get; }
    public Terminal[] Terminals { get; }
    public long? FetchedAt => Entries.Min(e => (long?)e.Provider.Data.FetchedAt);

    public MarketBook(IEnumerable<ProviderMarket> providers, Settings settings)
    {
        var markets = providers.ToArray();
        var available = markets.SelectMany(p => p.Data.AvailableTerminals().Select(t => (Provider: p, Terminal: t)));
        var maps = markets.ToDictionary(p => p.Id, _ => new Dictionary<int, Terminal>());
        var terminals = new Dictionary<int, Terminal>();
        foreach (var group in available.GroupBy(x => Location(x.Terminal)))
        {
            // An ambiguous name within one provider is not a safe match.
            var unique = group.DistinctBy(x => x.Provider.Id).Count() == group.Count();
            Terminal? shared = null;
            foreach (var (provider, terminal) in group.OrderByDescending(x => x.Provider.Id == settings.SourceId))
            {
                var id = provider.Id == settings.SourceId ? terminal.Id : DisplayId(provider.Id, terminal.Id);
                while (id < 0 && (terminals.ContainsKey(id) || aliases.ContainsKey(id)))
                    id = id == -1 ? int.MinValue : id + 1;
                if (shared == null || !unique)
                {
                    shared = terminal with { Id = id };
                    if (settings.AdditionalSources.Length > 0)
                    {
                        // Native orbit IDs are also provider-specific.
                        shared = shared with { OrbitName = terminal.GetOrbit().Name, IdOrbit = null, IdPlanet = null };
                        if (!unique) shared = shared with { Name = $"{terminal.Name} · {provider.Name}" };
                    }
                    terminals.Add(id, shared);
                }
                else aliases.Add(id, shared.Id);
                maps[provider.Id].Add(terminal.Id, shared);
            }
        }
        Terminals = terminals.Values.OrderBy(t => t.Name).ToArray();
        Entries = markets.Select(p => new Entry(p, maps[p.Id])).ToArray();
    }

    private static (string, string, string, string) Location(Terminal t) =>
        (t.StarSystemName, t.GetOrbit().Name, t.MoonName ?? "", t.Name);

    // Keep existing positive IDs for the primary provider and stable negative
    // picker IDs for the others, independent of fetch order.
    private static int DisplayId(string provider, int nativeId) =>
        BinaryPrimitives.ReadInt32BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes($"{provider}/{nativeId}"))) | int.MinValue;

    public Terminal[] Match(TelemetrySnapshot telemetry) => Entries
        .SelectMany(e => e.Provider.Data.Terminals.Where(t => t.Available &&
            (telemetry.SystemName == null || t.StarSystemName.Equals(telemetry.SystemName, StringComparison.OrdinalIgnoreCase)) &&
            t.Matches(telemetry.Name)).Select(t => e.Locations[t.Id]))
        .DistinctBy(t => t.Id).OrderBy(t => t.Name).ToArray();

    public Route[] Rank(Settings settings, decimal cargo, decimal budget, IEnumerable<int> origins, bool sameSystem,
        decimal roi = 0, int[]? destinations = null)
    {
        var ids = origins.ToHashSet();
        List<Route> routes = [];
        foreach (var entry in Entries)
        {
            var provider = entry.Provider;
            var native = entry.Locations.Where(p => ids.Contains(p.Value.Id)).Select(p => p.Key);
            var targets = destinations == null ? null :
                entry.Locations.Where(p => destinations.Contains(p.Value.Id)).Select(p => p.Key);
            foreach (var route in Routes.Candidates(provider.Data, settings.Reports(provider.Id), native,
                cargo, budget, sameSystem, roi, targets))
                routes.Add(route with
                {
                    Origin = entry.Locations[route.Origin.Id],
                    Destination = entry.Locations[route.Destination.Id],
                    ProviderId = provider.Id,
                    ProviderName = provider.Name,
                    ShowOrigin = ids.Count > 1
                });
        }
        return Routes.OrderByProfit(routes);
    }
}
