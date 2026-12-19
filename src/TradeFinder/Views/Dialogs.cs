using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TradeFinder;

internal sealed class HistoryDialog : ShadUI.Window;

public partial class MainWindow
{
    private async void OpenSettings(object? sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(settings, Overlay.NativeWayland);
        if (!await dialog.ShowDialog<bool>(this)) return;
        var previous = (settings.TelemetryProfile, settings.SessionPassphrase);
        dialog.ApplyTo(settings);
        ApplyFonts();
        Save();
        Overlay.Apply(settings.Overlay);
        if (monitor == null || previous != (settings.TelemetryProfile, settings.SessionPassphrase)) Connect();
        planner.Calculate(true);
        RenderPlanner();
    }

    private async void OpenImport(object? sender, RoutedEventArgs e)
    {
        if (planner.Market == null) return;
        var dialog = new ImportWindow(planner.Market, planner.Origin?.Id ?? 0);
        if (await dialog.ShowDialog<List<Observation>?>(this) is not { } batch) return;
        Change(() =>
        {
            settings.Apply(batch);
            planner.Calculate();
        });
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
        var names = planner.Market?.Catalog();
        void Populate()
        {
            list.Children.Clear();
            list.Children.Add(new TextBlock { Classes = { "heading" }, Text = "Local price overrides" });
            list.Children.Add(new TextBlock
            {
                Classes = { "detail" },
                Text = settings.Observations.Count == 0
                ? "No prices saved. Use Import screenshot to add a correction."
                : "Only reports newer than UEX affect routes. Remove a report to use the UEX price."
            });
            foreach (var o in settings.Observations.OrderByDescending(o => o.ObservedAt))
            {
                var terminal = planner.Market?.Terminals.FirstOrDefault(t => t.Id == o.TerminalId)?.Name ?? $"Terminal {o.TerminalId}";
                var name = names?.GetValueOrDefault(o.CommodityId) ?? $"Commodity {o.CommodityId}";
                var remove = new Button { Classes = { "Outline" }, Content = "Remove" };
                remove.Click += (_, _) =>
                {
                    Change(() => { settings.Observations.Remove(o); planner.Calculate(); });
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
                            new TextBlock { Classes = { "detail" }, Text = $"{terminal}  ·  {DateTimeOffset.FromUnixTimeMilliseconds(o.ObservedAt).LocalDateTime:g}" }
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
