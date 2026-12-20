using Avalonia.Controls;
using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;

namespace TradeFinder.Features.PriceReports;

internal sealed class HistoryDialog : ShadUI.Window
{
    private readonly StackPanel list = new() { Spacing = 12, Margin = new(24) };
    private readonly Settings settings;
    private readonly MarketSession markets;
    private readonly Action changed;

    public HistoryDialog(Settings settings, MarketSession markets, Action changed)
    {
        this.settings = settings;
        this.markets = markets;
        this.changed = changed;
        Title = "Price overrides";
        Width = 660;
        Height = 470;
        MinWidth = 500;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = list };
        Populate();
    }

    private void Populate()
    {
        var reports = settings.ActiveIds.SelectMany(id => settings.Reports(id).Select(report => (id, report)))
            .OrderByDescending(r => r.report.ObservedAt).ToArray();
        list.Children.Clear();
        list.Children.Add(new TextBlock { Classes = { "heading" }, Text = "Local price overrides" });
        list.Children.Add(new TextBlock
        {
            Classes = { "detail" },
            Text = reports.Length == 0
                ? "No prices saved. Use Import screenshot to add a correction."
                : "Each report overrides older prices from its own provider."
        });
        var catalogs = markets.ActiveMarkets.ToDictionary(m => m.Id, m => m.Data.Catalog());
        foreach (var (id, report) in reports)
        {
            var terminal = markets.GetMarket(id)?.Terminals.FirstOrDefault(t => t.Id == report.TerminalId)?.Name
                ?? $"Terminal {report.TerminalId}";
            var name = catalogs.GetValueOrDefault(id)?.GetValueOrDefault(report.CommodityId)
                ?? $"Commodity {report.CommodityId}";
            var remove = new Button { Classes = { "Outline" }, Content = "Remove" };
            remove.Click += (_, _) =>
            {
                settings.RemoveReport(id, report);
                changed();
                Populate();
            };
            DockPanel.SetDock(remove, Dock.Right);
            var observed = DateTimeOffset.FromUnixTimeMilliseconds(report.ObservedAt).LocalDateTime;
            var details = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = $"{name}  ·  {report.Side.ToUpperInvariant()}   {report.Price:#,0.##} aUEC / SCU" },
                    new TextBlock { Classes = { "detail" }, Text = $"{markets.ProviderName(id)}  ·  {terminal}  ·  {observed:g}" }
                }
            };
            list.Children.Add(new ShadUI.Card { Content = new DockPanel { Children = { remove, details } } });
        }
    }
}
