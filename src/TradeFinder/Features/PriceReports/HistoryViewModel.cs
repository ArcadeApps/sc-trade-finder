using System.Collections.ObjectModel;
using System.Windows.Input;
using ReactiveUI;
using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;

namespace TradeFinder.Features.PriceReports;

internal sealed record HistoryEntry(string Price, string Details, ICommand Remove);

internal sealed class HistoryViewModel : ReactiveObject
{
    private readonly Settings settings;
    private readonly MarketSession markets;
    private readonly Action changed;

    public HistoryViewModel(Settings settings, MarketSession markets, Action changed)
    {
        this.settings = settings;
        this.markets = markets;
        this.changed = changed;
        Load();
    }

    public ObservableCollection<HistoryEntry> Entries { get; } = [];
    public string Hint => Entries.Count == 0
        ? "No prices saved. Use Import screenshot to add a correction."
        : "Each report overrides older prices from its own provider.";

    private void Load()
    {
        var catalogs = markets.ActiveMarkets.ToDictionary(m => m.Id, m => m.Data.Catalog());
        var reports = settings.ActiveIds.SelectMany(id => settings.Reports(id).Select(report => (id, report)))
            .OrderByDescending(r => r.report.ObservedAt);
        foreach (var (id, report) in reports)
        {
            var terminal = markets.GetMarket(id)?.Terminals.FirstOrDefault(t => t.Id == report.TerminalId)?.Name
                ?? $"Terminal {report.TerminalId}";
            var name = catalogs.GetValueOrDefault(id)?.GetValueOrDefault(report.CommodityId)
                ?? $"Commodity {report.CommodityId}";
            var observed = DateTimeOffset.FromUnixTimeMilliseconds(report.ObservedAt).LocalDateTime;
            Entries.Add(new($"{name}  ·  {report.Side.ToUpperInvariant()}   {report.Price:#,0.##} aUEC / SCU",
                $"{markets.ProviderName(id)}  ·  {terminal}  ·  {observed:g}",
                ReactiveCommand.Create<HistoryEntry>(entry =>
                {
                    settings.RemoveReport(id, report);
                    Entries.Remove(entry);
                    this.RaisePropertyChanged(nameof(Hint));
                    changed();
                })));
        }
    }
}
