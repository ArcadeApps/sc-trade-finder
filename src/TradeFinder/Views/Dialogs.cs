using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TradeFinder;

internal sealed class HistoryDialog : ShadUI.Window;

public partial class MainWindow
{
    private async void OpenSettings(object? sender, RoutedEventArgs e) => await ShowSettings();

    private async Task ShowSettings(bool showPlugins = false)
    {
        var dialog = new SettingsWindow(settings, Overlay.NativeWayland, storage, plugins);
        if (showPlugins) dialog.ShowPlugins();
        if (!await dialog.ShowDialog<bool>(this)) return;
        var previous = (settings.TelemetryProfile, settings.SessionPassphrase);
        var oldSources = settings.ActiveIds;
        dialog.ApplyTo(settings);
        var switched = !oldSources.SequenceEqual(settings.ActiveIds);
        if (switched) LoadMarkets(reset: true);
        else planner.Calculate(keepSelection: true);
        ApplyFonts();
        Save();
        Overlay.Apply(settings.Overlay);
        if (monitor == null || previous != (settings.TelemetryProfile, settings.SessionPassphrase)) Connect();
        RenderPlanner();
        if (switched || dialog.ConfigurationChanged)
            await RefreshMarket(restart: true);
    }

    private async void OpenImport(object? sender, RoutedEventArgs e)
    {
        var entries = planner.Book.Entries;
        if (entries.Length == 0) return;
        var entry = entries.FirstOrDefault(e => e.Provider.Id == planner.Active?.ProviderId) ?? entries[0];
        if (entries.Length > 1)
        {
            var picker = new HistoryDialog { Title = "Apply reports to", Width = 380, SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var list = new StackPanel { Margin = new(20), Spacing = 10 };
            picker.Content = list;
            foreach (var item in entries.OrderByDescending(e => e == entry))
            {
                var choose = new Button { Content = item.Provider.Name, Classes = { item == entry ? "Primary" : "Outline" } };
                choose.Click += (_, _) => picker.Close(item);
                list.Children.Add(choose);
            }
            if (await picker.ShowDialog<MarketBook.Entry?>(this) is not { } selected) return;
            entry = selected;
        }
        var dialog = new ImportWindow(entry.Provider.Data, entry.NativeId(planner.Origin?.Id))
            { Title = $"Import screenshot · {entry.Provider.Name}" };
        if (await dialog.ShowDialog<List<Observation>?>(this) is not { } batch) return;
        ChangeSettings(() => settings.Apply(batch, entry.Provider.Id));
    }

    private async void OpenHistory(object? sender, RoutedEventArgs e)
    {
        var list = new StackPanel { Spacing = 12, Margin = new(24) };
        var dialog = new HistoryDialog
        {
            Title = "Price overrides",
            Width = 660,
            Height = 470,
            MinWidth = 500,
            MinHeight = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new ScrollViewer { Content = list }
        };
        var catalogs = markets.ToDictionary(m => m.Key, m => m.Value.Catalog());
        void Populate()
        {
            list.Children.Clear();
            list.Children.Add(new TextBlock { Classes = { "heading" }, Text = "Local price overrides" });
            list.Children.Add(new TextBlock
            {
                Classes = { "detail" },
                Text = settings.ActiveIds.All(id => settings.Reports(id).Count == 0)
                ? "No prices saved. Use Import screenshot to add a correction."
                : "Each report overrides older prices from its own provider."
            });
            var reports = settings.ActiveIds.SelectMany(id => settings.Reports(id).Select(o => (id, o)));
            foreach (var (id, o) in reports.OrderByDescending(r => r.o.ObservedAt))
            {
                var terminal = markets.GetValueOrDefault(id)?.Terminals.FirstOrDefault(t => t.Id == o.TerminalId)?.Name ?? $"Terminal {o.TerminalId}";
                var name = catalogs.GetValueOrDefault(id)?.GetValueOrDefault(o.CommodityId) ?? $"Commodity {o.CommodityId}";
                var remove = new Button { Classes = { "Outline" }, Content = "Remove" };
                remove.Click += (_, _) =>
                {
                    ChangeSettings(() => settings.RemoveReport(id, o));
                    Populate();
                };
                DockPanel.SetDock(remove, Dock.Right);
                list.Children.Add(new ShadUI.Card
                {
                    Content = new DockPanel
                    {
                        Children =
                    {
                        remove, new StackPanel { Spacing = 6, Children =
                        {
                            new TextBlock { Text = $"{name}  ·  {o.Side.ToUpperInvariant()}   {o.Price:#,0.##} aUEC / SCU" },
                            new TextBlock { Classes = { "detail" }, Text = $"{ProviderName(id)}  ·  {terminal}  ·  {DateTimeOffset.FromUnixTimeMilliseconds(o.ObservedAt).LocalDateTime:g}" }
                        }}
                    }
                    }
                });
            }
        }
        Populate();
        await dialog.ShowDialog(this);
    }
}
