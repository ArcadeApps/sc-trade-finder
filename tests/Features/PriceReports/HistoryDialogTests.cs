using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TradeFinder.Features.MarketSync;
using TradeFinder.Features.PriceReports;
using TradeFinder.Shared;
using Xunit;

namespace TradeFinder.Tests;

public class HistoryDialogTests
{
    [AvaloniaFact]
    public void RemoveTargetsOnlyTheSelectedProviderAndUpdatesTheList()
    {
        var settings = new Settings();
        settings.EnableSources(["uex", "offline"]);
        settings.Apply([new(1, 1, "buy", 80, 1000)]);
        settings.Apply([new(1, 1, "buy", 90, 2000)], "offline");
        var storage = new Storage(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        var markets = new MarketSession(storage, settings, SampleMarket.Create());
        var changes = 0;
        var dialog = new HistoryDialog(new HistoryViewModel(settings, markets, () => changes++));
        dialog.Show();
        var buttons = dialog.GetLogicalDescendants().OfType<Button>().Where(b => Equals(b.Content, "Remove"));
        Assert.Equal(2, buttons.Count());
        var remove = buttons.First();
        remove.Command!.Execute(remove.CommandParameter);
        Assert.Equal(1, changes);
        Assert.Empty(settings.Reports("offline"));
        Assert.Single(settings.Observations);
        Assert.Single(buttons);
        dialog.Close();
    }
}
