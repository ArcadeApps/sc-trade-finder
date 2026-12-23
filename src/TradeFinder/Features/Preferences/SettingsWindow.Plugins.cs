using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Lucide.Avalonia;
using TradeFinder.Features.MarketSync;

namespace TradeFinder.Features.Preferences;

public partial class SettingsWindow
{
    internal void ShowPlugins() => Tabs.SelectedIndex = 1;

    private async void ConfigurePlugin(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: PluginViewModel { Source: { } source } plugin }) return;
        var dialog = CreateConfiguration(source);
        if (!await dialog.ShowDialog<bool>(this)) return;
        SaveConfiguration(source, dialog);
        plugin.ConfigurationUpdated();
    }

    internal PluginDialog CreateConfiguration(MarketSource source) =>
        new(source, model.Configuration(source.Id, false), model.Configuration(source.Id, true));

    internal void SaveConfiguration(MarketSource source, PluginDialog dialog)
    {
        foreach (var (field, input) in dialog.Inputs)
            model.SaveConfiguration(source.Id, field, input.Text);
    }
}

internal sealed class PluginDialog : ShadUI.Window
{
    internal Dictionary<PluginField, TextBox> Inputs { get; } = [];

    internal PluginDialog(MarketSource source, Dictionary<string, string> options, Dictionary<string, string> secrets)
    {
        Title = $"Configure {source.Name}";
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = 480;
        Height = 350;
        MinWidth = 340;
        MinHeight = 250;
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock { Classes = { "heading" }, Text = source.Name });
        foreach (var field in source.Fields)
        {
            panel.Children.Add(new TextBlock { Text = field.Label + (field.Secret ? "  ·  This session only" : "") });
            var input = new TextBox { Text = (field.Secret ? secrets : options).GetValueOrDefault(field.Key) };
            if (field.Secret) input.PasswordChar = '●';
            Inputs.Add(field, input);
            panel.Children.Add(input);
            if (field.Help != null) panel.Children.Add(new TextBlock { Classes = { "detail" }, Text = field.Help });
        }
        var cancel = new Button { Content = "Cancel", Classes = { "Outline" } };
        var save = new Button { Content = "Done", Classes = { "Primary" } };
        ShadUI.ButtonAssist.SetIcon(save, new LucideIcon { Kind = LucideIconKind.Check, Size = 16 });
        cancel.Click += (_, _) => Close(false);
        save.Click += (_, _) => Close(true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10, Children = { cancel, save } };
        DockPanel.SetDock(buttons, Dock.Bottom);
        Content = new DockPanel { Margin = new(20), Children = { buttons, new ScrollViewer { Content = panel } } };
    }
}
