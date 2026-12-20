using Avalonia.Controls;
using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;

namespace TradeFinder.Features.PriceReports;

internal sealed record ReportTarget(ProviderMarket Provider, int Origin);
internal sealed record ReportBatch(string ProviderId, List<Observation> Reports);

public partial class ImportWindow
{
    private sealed class ProviderPicker : ShadUI.Window;

    internal static async Task<ReportBatch?> Collect(Window owner, ReportTarget[] targets, string? preferredId)
    {
        if (targets.Length == 0) return null;
        var target = targets.FirstOrDefault(t => t.Provider.Id == preferredId) ?? targets[0];
        if (targets.Length > 1)
        {
            var list = new StackPanel { Margin = new(20), Spacing = 10 };
            var picker = new ProviderPicker
            {
                Title = "Apply reports to", Width = 380, SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = list
            };
            foreach (var item in targets.OrderByDescending(t => t == target))
            {
                var choose = new Button { Content = item.Provider.Name, Classes = { item == target ? "Primary" : "Outline" } };
                choose.Click += (_, _) => picker.Close(item);
                list.Children.Add(choose);
            }
            if (await picker.ShowDialog<ReportTarget?>(owner) is not { } selected) return null;
            target = selected;
        }

        var dialog = new ImportWindow(target.Provider.Data, target.Origin)
            { Title = $"Import screenshot · {target.Provider.Name}" };
        var reports = await dialog.ShowDialog<List<Observation>?>(owner);
        return reports == null ? null : new(target.Provider.Id, reports);
    }
}
