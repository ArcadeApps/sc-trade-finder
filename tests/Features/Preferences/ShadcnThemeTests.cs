using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using TradeFinder.Features.Preferences;
using TradeFinder.Shared;
using TradeFinder.Shell;
using Xunit;

namespace TradeFinder.Tests;

public class ShadcnThemeTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-theme-");
    public void Dispose() => temp.Delete(true);

    private const string Example = "https://ui.shadcn.com/create?preset=b3vYglS8no";

    private sealed class Registry : HttpMessageHandler
    {
        public string Json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/shadcn-b3vYglS8no.json"));
        public int Calls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            Assert.Equal("https://ui.shadcn.com/init?preset=b3vYglS8no", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(Json) });
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://ui.shadcn.com/create")]
    [InlineData("https://ui.shadcn.com.example.com/create?preset=b3vYglS8no")]
    [InlineData("https://ui.shadcn.com/create?preset=b3vYglS8no%26other")]
    [InlineData("https://ui.shadcn.com/create?preset=first&preset=second")]
    public async Task InvalidInputNeverMakesARequest(string input)
    {
        var registry = new Registry();
        using var client = new HttpClient(registry);
        await Assert.ThrowsAsync<InvalidDataException>(() => ShadcnTheme.Download(input, CancellationToken.None, client));
        Assert.Equal(0, registry.Calls);
    }

    private static void Click(SettingsWindow dialog, string button)
    {
        dialog.FindControl<Button>(button)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void ExampleIsStagedUntilSaveAndResetsWithPlannerColors()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings { Colors = { ["OverlayTitleColor"] = "#00FFFF" }, FontScales = { ["body"] = 110 } };
        var window = new MainWindow(storage, (settings, SampleMarket.Create(), null));
        window.Show();
        using var client = new HttpClient(new Registry());
        window.Plan.FindControl<Button>("Setup")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var dialog = Assert.IsType<SettingsWindow>(Assert.Single(window.OwnedWindows));
        dialog.ThemeClient = client;
        var tabs = dialog.FindControl<TabControl>("Tabs")!;
        tabs.SelectedItem = dialog.FindControl<TabItem>("Experimental");
        Assert.True(dialog.FindControl<TabItem>("Experimental")!.IsVisible);
        Assert.Equal(OperatingSystem.IsLinux(), dialog.FindControl<StackPanel>("LinuxDisplay")!.IsVisible);
        dialog.FindControl<TextBox>("ThemePreset")!.Text = Example;
        Click(dialog, "ImportThemeButton");
        var status = dialog.FindControl<TextBlock>("ThemeStatus")!;
        Assert.Contains("Colors imported", status.Text);
        Assert.True(status.IsVisible);
        Assert.Single(settings.Colors);
        Assert.Equal(Color.Parse("#0E0E14"), ((ISolidColorBrush)window.Background!).Color);
        Click(dialog, "SaveButton");
        Assert.False(status.IsVisible);
        var saved = storage.Load().Settings;
        Assert.Equal("#9F2D00", saved.Colors["PrimaryColor"]);
        Assert.Equal("#FFF7ED", saved.Colors["PrimaryForegroundColor"]);
        Assert.Equal("#FF6900", saved.Colors["HighlightColor"]);
        Assert.Equal("#FFB86A", saved.Colors["ProfitColor"]);
        Assert.Equal("#2F2F32", saved.Colors["BorderColor"]);
        Assert.Equal("#00FFFF", saved.Colors["OverlayTitleColor"]);
        Assert.Equal(110, saved.Scale("body"));
        Assert.Equal(Color.Parse("#09090B"), ((ISolidColorBrush)window.Background!).Color);
        var card = window.Plan.FindControl<ShadUI.Card>("Recommendation")!;
        Assert.Equal(Color.Parse("#18181B"), ((ISolidColorBrush)card.Background!).Color);
        dialog.Close();

        window.Plan.FindControl<Button>("Setup")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        dialog = Assert.IsType<SettingsWindow>(Assert.Single(window.OwnedWindows));
        Click(dialog, "SaveButton");
        Assert.Equal("#18181B", storage.Load().Settings.Colors["CardBackgroundColor"]);
        dialog.FindControl<TabControl>("Tabs")!.SelectedItem = dialog.FindControl<TabItem>("Appearance");
        dialog.UpdateLayout();
        var primary = dialog.GetVisualDescendants().OfType<ColorPicker>()
            .Single(p => AutomationProperties.GetName(p) == "Primary buttons and controls");
        primary.Color = Colors.Navy;
        Click(dialog, "SaveButton");
        Assert.DoesNotContain("PrimaryForegroundColor", settings.Colors.Keys);
        Assert.Equal(Colors.White, ((ISolidColorBrush)dialog.FindControl<Button>("SaveButton")!.Foreground!).Color);
        Click(dialog, "ResetColorsButton");
        Click(dialog, "SaveButton");
        Assert.DoesNotContain("CardBackgroundColor", storage.Load().Settings.Colors.Keys);
        Assert.Equal(Color.Parse("#1B1829"), ((ISolidColorBrush)card.Background!).Color);
        dialog.Close();
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void WidgetLayoutFollowsPlannerThemeAndSelectionWithoutReplacingOverlayColors()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings { Colors = { ["OverlayBackgroundColor"] = "#000080" } };
        var window = new MainWindow(storage, (settings, SampleMarket.Create(), null));
        window.Show();
        using var client = new HttpClient(new Registry());
        window.Plan.FindControl<Button>("Setup")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var dialog = Assert.IsType<SettingsWindow>(Assert.Single(window.OwnedWindows));
        dialog.ThemeClient = client;
        var tabs = dialog.FindControl<TabControl>("Tabs")!;
        tabs.SelectedItem = dialog.FindControl<TabItem>("Experimental");
        dialog.FindControl<TextBox>("ThemePreset")!.Text = Example;
        Click(dialog, "ImportThemeButton");
        tabs.SelectedIndex = 2;
        dialog.UpdateLayout();
        var preview = dialog.FindControl<Canvas>("Preview")!;
        var route = preview.Children.OfType<Border>().Single(tile => tile.Tag as string == "route");
        var location = preview.Children.OfType<Border>().Single(tile => tile.Tag as string == "location");
        static Color Fill(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
        static Color Label(Border tile) => Fill(tile.GetVisualDescendants().OfType<TextBlock>().Single().Foreground);

        Click(dialog, "SaveButton");
        Assert.Equal("#000080", settings.Colors["OverlayBackgroundColor"]);
        Assert.Equal(Color.Parse("#18181B"), Fill(preview.Background));
        Assert.Equal(Color.Parse("#9F2D00"), Fill(route.Background));
        Assert.Equal(Color.Parse("#FFF7ED"), Label(route));
        Assert.Equal(Color.Parse("#2F2F32"), Fill(location.Background));
        Assert.Equal(Color.Parse("#FAFAFA"), Label(location));

        dialog.FindControl<ComboBox>("Widgets")!.SelectedIndex = 1;
        Assert.Equal(Color.Parse("#9F2D00"), Fill(location.Background));
        Assert.Equal(Color.Parse("#FFF7ED"), Label(location));
        Assert.Equal(Color.Parse("#2F2F32"), Fill(route.Background));
        Assert.Equal(Color.Parse("#FAFAFA"), Label(route));

        Click(dialog, "ResetColorsButton");
        Click(dialog, "SaveButton");
        Assert.Equal(Color.Parse("#171721"), Fill(preview.Background));
        Assert.Equal(Color.Parse("#A78BFA"), Fill(location.Background));
        Assert.Equal(Color.Parse("#170E2C"), Label(location));
        dialog.Close();
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void PresetCodeCanIncludeOverlayAndFailedRetryLeavesDraftIntact()
    {
        var registry = new Registry();
        using var client = new HttpClient(registry);
        var settings = new Settings();
        var dialog = new SettingsWindow(settings) { ThemeClient = client };
        dialog.Show();
        dialog.FindControl<TextBox>("ThemePreset")!.Text = " b3vYglS8no ";
        dialog.FindControl<CheckBox>("IncludeOverlay")!.IsChecked = true;
        Click(dialog, "ImportThemeButton");
        registry.Json = registry.Json.Replace("oklch(0.47 0.157 37.304)", "#AA00FF")
            .Replace("oklch(0.704 0.191 22.216)", "oklch(NaN 0 0)");
        Click(dialog, "ImportThemeButton");
        Assert.Contains("unsupported", dialog.FindControl<TextBlock>("ThemeStatus")!.Text);
        Assert.True(dialog.FindControl<Button>("SaveButton")!.IsEnabled);
        var draft = new Settings();
        dialog.ApplyTo(draft);
        Assert.Equal("#9F2D00", draft.Colors["PrimaryColor"]);
        Assert.Equal("#FF6900", draft.Colors["OverlayTitleColor"]);
        Assert.Equal("#18181B", draft.Colors["OverlayBackgroundColor"]);
        Assert.Equal("#2F2F32", draft.Colors["OverlayBorderColor"]);
        dialog.Close();
        Assert.Empty(settings.Colors);
    }
}
