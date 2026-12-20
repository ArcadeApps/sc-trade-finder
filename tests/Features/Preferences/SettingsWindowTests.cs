using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TradeFinder.Features.Preferences;
using TradeFinder.Shared;
using TradeFinder.Shell;
using Xunit;

namespace TradeFinder.Tests;

public class SettingsWindowTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-tests-");
    public void Dispose() => temp.Delete(true);

    [AvaloniaFact]
    public void SettingsAreDraftsUntilApplied()
    {
        var s = new Settings();
        var dialog = new SettingsWindow(s);
        dialog.Show();
        dialog.FindControl<NumericUpDown>("OffsetX")!.Value = 80;
        Assert.Equal(24, s.Overlay.Widgets["route"].MarginX);
        dialog.ApplyTo(s);
        Assert.Equal(80, s.Overlay.Widgets["route"].MarginX);
        dialog.Close();
    }

    [AvaloniaFact]
    public void TelemetrySettingsPersistOnlyProfilePathAndBudgetPreference()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings();
        var dialog = new SettingsWindow(settings);
        dialog.Show();
        var profile = Path.Combine(temp.FullName, "Star Citizen", "attributes.xml");
        dialog.FindControl<TextBox>("PathField")!.Text = profile;
        dialog.FindControl<TextBox>("Passphrase")!.Text = "session-only";
        dialog.FindControl<CheckBox>("LiveBalance")!.IsChecked = true;
        Assert.Empty(settings.SessionPassphrase);
        dialog.ApplyTo(settings);
        dialog.Close();
        Assert.Equal("session-only", settings.SessionPassphrase);
        storage.Save(settings);
        var json = File.ReadAllText(Path.Combine(temp.FullName, "companion.json"));
        Assert.DoesNotContain("session-only", json);
        Assert.DoesNotContain("gameLogPath", json);
        var saved = storage.Load().Settings;
        Assert.Equal(profile, saved.TelemetryProfile);
        Assert.True(saved.UseLiveBalance);
        Assert.Empty(saved.SessionPassphrase);
    }

    [AvaloniaFact]
    public void WaylandIsOptInAndPreservesX11InputSettings()
    {
        var storage = new Storage(temp.FullName);
        File.WriteAllText(Path.Combine(temp.FullName, "companion.json"), """{"overlay":{"clickThrough":false}}""");
        var settings = storage.Load().Settings;
        var dialog = new SettingsWindow(settings);
        dialog.Show();
        var wayland = dialog.FindControl<CheckBox>("Wayland")!;
        Assert.False(wayland.IsChecked);
        wayland.IsChecked = true;
        Assert.False(settings.ExperimentalWayland);
        dialog.ApplyTo(settings);
        storage.Save(settings);
        dialog.Close();

        var saved = storage.Load().Settings;
        Assert.True(saved.ExperimentalWayland);
        var native = new SettingsWindow(saved, nativeWayland: true);
        native.Show();
        Assert.False(native.FindControl<CheckBox>("PassThrough")!.IsVisible);
        wayland = native.FindControl<CheckBox>("Wayland")!;
        Assert.True(wayland.IsChecked);
        wayland.IsChecked = false;
        native.ApplyTo(saved);
        native.Close();
        Assert.False(saved.ExperimentalWayland);
        Assert.False(saved.Overlay.ClickThrough);
    }

    private static SettingsWindow OpenAppearance(MainWindow window)
    {
        window.Plan.FindControl<Button>("Setup")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var dialog = Assert.IsType<SettingsWindow>(Assert.Single(window.OwnedWindows));
        dialog.FindControl<TabControl>("Tabs")!.SelectedIndex = 3;
        dialog.UpdateLayout();
        return dialog;
    }

    private static void SaveAppearance(SettingsWindow dialog)
    {
        dialog.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static Dictionary<string, ColorPicker> Pickers(SettingsWindow dialog) =>
        dialog.GetVisualDescendants().OfType<ColorPicker>().ToDictionary(p => AutomationProperties.GetName(p)!);

    [AvaloniaFact]
    public void ColorsApplyOnSaveAndResetIndependentlyOfTextSize()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings { FontScales = { ["body"] = 110 } };
        var window = new MainWindow(storage, (settings, SampleMarket.Create(), null));
        window.Show();
        var dialog = OpenAppearance(window);
        var profit = window.Plan.FindControl<TextBlock>("Profit")!;
        var pickers = Pickers(dialog);
        var gain = pickers["Profit and success messages"];
        Assert.False(gain.IsAlphaEnabled);

        gain.Color = Colors.Gold;
        pickers["Window background"].Color = Colors.DarkSlateBlue;
        pickers["Primary buttons and controls"].Color = Colors.Navy;
        pickers["Route highlights"].Color = Colors.Cyan;
        Assert.Empty(settings.Colors);
        Assert.Equal(Color.Parse("#64E2B1"), ((ISolidColorBrush)profit.Foreground!).Color);

        SaveAppearance(dialog);
        Assert.Equal(Colors.Gold, ((ISolidColorBrush)profit.Foreground!).Color);
        Assert.Equal(Colors.Cyan, ((ISolidColorBrush)window.Plan.FindControl<TextBlock>("Rank")!.Foreground!).Color);
        Assert.Equal(Colors.DarkSlateBlue, ((ISolidColorBrush)window.Background!).Color);
        var importLabel = window.FindControl<Button>("Import")!.GetVisualDescendants()
            .OfType<TextBlock>().Single(x => x.Text == "Import screenshot");
        Assert.Equal(Colors.White, ((ISolidColorBrush)importLabel.Foreground!).Color);
        Assert.Equal(Colors.Navy, ((ISolidColorBrush)window.FindControl<Button>("Import")!.Background!).Color);
        var saved = storage.Load().Settings;
        Assert.Equal("#FFD700", saved.Colors["ProfitColor"]);

        dialog = OpenAppearance(window);
        gain = Pickers(dialog)["Profit and success messages"];
        dialog.FindControl<Button>("ResetColorsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(Color.Parse("#64E2B1"), gain.Color);
        Assert.Equal(Colors.Gold, ((ISolidColorBrush)profit.Foreground!).Color);
        SaveAppearance(dialog);
        Assert.Equal(Color.Parse("#64E2B1"), ((ISolidColorBrush)profit.Foreground!).Color);
        Assert.Equal(110, settings.Scale("body"));
        window.Stop();
        window.Close();

        storage.Save(saved);
        var reopened = new MainWindow(storage);
        reopened.Show();
        var restoredProfit = reopened.Plan.FindControl<TextBlock>("Profit")!;
        Assert.Equal(Colors.Gold, ((ISolidColorBrush)restoredProfit.Foreground!).Color);
        reopened.Stop();
        reopened.Close();
    }

    [AvaloniaFact]
    public void OverlayColorsPreviewLocallyAndSaveAndResetSeparately()
    {
        var storage = new Storage(temp.FullName);
        storage.Save(new Settings { Colors = { ["HighlightColor"] = "#00FFFF" } });
        var window = new MainWindow(storage);
        window.Show();
        var dialog = OpenAppearance(window);
        var pickers = Pickers(dialog);
        var sample = dialog.FindControl<ContentControl>("OverlaySample")!;
        Assert.Equal(0.9, sample.Opacity);
        var widget = Assert.IsType<Border>(sample.Content);
        var lines = Assert.IsType<StackPanel>(widget.Child).Children.Cast<TextBlock>().ToArray();
        var title = (ISolidColorBrush)Application.Current!.Resources["OverlayTitle"]!;
        Assert.Equal(Colors.Cyan, title.Color);
        Assert.Equal(Colors.Cyan, pickers["Widget titles"].Color);

        pickers["Widget titles"].Color = Colors.Gold;
        pickers["Widget text"].Color = Colors.Coral;
        pickers["Widget background"].Color = Colors.Navy;
        pickers["Widget border"].Color = Colors.Teal;
        dialog.FindControl<NumericUpDown>("Alpha")!.Value = 65;
        Assert.Equal(0.65, sample.Opacity);
        Assert.Equal(Colors.Gold, ((ISolidColorBrush)lines[0].Foreground!).Color);
        Assert.Equal(Colors.Coral, ((ISolidColorBrush)lines[1].Foreground!).Color);
        Assert.Equal(Colors.Navy, ((ISolidColorBrush)widget.Background!).Color);
        Assert.Equal(Colors.Teal, ((ISolidColorBrush)widget.BorderBrush!).Color);
        Assert.Equal(Colors.Cyan, title.Color);

        SaveAppearance(dialog);
        Assert.Equal(Colors.Gold, title.Color);
        var saved = storage.Load().Settings.Colors;
        Assert.Equal("#00FFFF", saved["HighlightColor"]);
        Assert.Equal("#FFD700", saved["OverlayTitleColor"]);
        Assert.Equal("#FF7F50", saved["OverlayTextColor"]);
        Assert.Equal("#000080", saved["OverlayBackgroundColor"]);
        Assert.Equal("#008080", saved["OverlayBorderColor"]);

        dialog = OpenAppearance(window);
        pickers = Pickers(dialog);
        dialog.FindControl<Button>("ResetOverlayColorsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(Colors.Cyan, pickers["Route highlights"].Color);
        Assert.Equal(Color.Parse("#BDA6FF"), pickers["Widget titles"].Color);
        Assert.Equal(Colors.White, pickers["Widget text"].Color);
        Assert.Equal(Colors.Gold, title.Color);
        pickers["Widget titles"].Color = Colors.Orange;
        dialog.FindControl<Button>("ResetColorsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(Colors.Orange, pickers["Widget titles"].Color);
        dialog.Close();
        Assert.Equal(Colors.Gold, title.Color);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void InvalidSavedColorsFallBackIndividually()
    {
        var settings = new Settings { Colors = { ["DetailColor"] = "#00000000", ["HeadingColor"] = "unknown",
            ["ProfitColor"] = "#abcdef" } };
        var dialog = new SettingsWindow(settings);
        dialog.ApplyTo(settings);
        Assert.Equal("#AAAABC", settings.Colors["DetailColor"]);
        Assert.Equal("#E5E5E5", settings.Colors["HeadingColor"]);
        Assert.Equal("#ABCDEF", settings.Colors["ProfitColor"]);
        dialog.Close();
    }

    [Theory]
    [InlineData(0, 80)]
    [InlineData(120.3, 120.5)]
    [InlineData(400, 200)]
    public void AppearanceClampsAndRounds(double input, double expected)
    {
        var s = new Settings();
        s.FontScales["body"] = input;
        Assert.Equal(expected, s.Scale("body"));
        Assert.Equal(100.5, s.Scale("profit"));
    }
}
