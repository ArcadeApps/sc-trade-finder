using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using TradeFinder.Features.MarketSync;

namespace TradeFinder.Features.Preferences;

public partial class SettingsWindow
{
    private readonly PluginCatalog plugins;
    private readonly HashSet<string> enabledIds;
    private readonly Dictionary<string, Dictionary<string, string>> options, secrets;
    internal bool ConfigurationChanged { get; private set; }
    internal void ShowPlugins() => Tabs.SelectedIndex = 1;

    private void ScanPlugins(object? sender, RoutedEventArgs e) => PopulatePlugins();

    private void PopulatePlugins()
    {
        plugins.Scan();
        PluginList.Children.Clear();
        foreach (var source in plugins.Sources) AddPlugin(source.Id, source);
        foreach (var id in enabledIds.Except(plugins.Sources.Select(p => p.Id))) AddPlugin(id, null);
        PluginErrors.Text = string.Join("\n", plugins.Errors);
        PluginErrors.IsVisible = plugins.Errors.Count > 0;
    }

    private void AddPlugin(string id, MarketSource? source)
    {
        var enabled = new CheckBox { Content = source?.Name ?? $"{id} (missing)", IsChecked = enabledIds.Contains(id), Tag = id };
        enabled.IsCheckedChanged += (_, _) =>
        {
            if (enabled.IsChecked == true) enabledIds.Add(id);
            else enabledIds.Remove(id);
        };
        var detail = new TextBlock { Classes = { "detail" } };
        void UpdateDetail() => detail.Text = source switch
        {
            null => "Using cached data only. Reinstall this provider or disable it.",
            { Fields.Length: 0 } => "No configuration needed",
            _ => string.Join("  ·  ", source.Fields.Select(f =>
                $"{f.Label} {((f.Secret ? secrets : options).GetValueOrDefault(id)?.ContainsKey(f.Key) == true ? "set" : "empty")}"))
        };
        UpdateDetail();
        var configure = new Button
        {
            Content = "Configure…", Classes = { "Outline", "small" }, VerticalAlignment = VerticalAlignment.Center,
            IsVisible = source is { Fields.Length: > 0 }, Tag = id
        };
        configure.Click += async (_, _) =>
        {
            if (source == null) return;
            var dialog = CreateConfiguration(source);
            if (!await dialog.ShowDialog<bool>(this)) return;
            SaveConfiguration(source, dialog);
            UpdateDetail();
        };
        DockPanel.SetDock(configure, Dock.Right);
        PluginList.Children.Add(new ShadUI.Card
        {
            Content = new DockPanel { Children = { configure, new StackPanel { Children = { enabled, detail } } } }
        });
    }

    internal PluginDialog CreateConfiguration(MarketSource source) =>
        new(source, options.GetValueOrDefault(source.Id) ?? [], secrets.GetValueOrDefault(source.Id) ?? []);

    internal void SaveConfiguration(MarketSource source, PluginDialog dialog)
    {
        foreach (var (field, input) in dialog.Inputs)
        {
            var target = field.Secret ? secrets : options;
            if (!target.TryGetValue(source.Id, out var values)) target[source.Id] = values = [];
            var value = input.Text ?? "";
            if (value.Length == 0) values.Remove(field.Key);
            else values[field.Key] = value;
            (field.Secret ? options : secrets).GetValueOrDefault(source.Id)?.Remove(field.Key);
        }
        ConfigurationChanged |= source.Fields.Length > 0;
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
        cancel.Click += (_, _) => Close(false);
        save.Click += (_, _) => Close(true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10, Children = { cancel, save } };
        DockPanel.SetDock(buttons, Dock.Bottom);
        Content = new DockPanel { Margin = new(20), Children = { buttons, new ScrollViewer { Content = panel } } };
    }
}
