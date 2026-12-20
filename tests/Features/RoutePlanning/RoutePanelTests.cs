using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TradeFinder.Shared;
using TradeFinder.Shell;
using Xunit;

namespace TradeFinder.Tests;

public class RoutePanelTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-tests-");
    public void Dispose() => temp.Delete(true);

    [AvaloniaFact]
    public void ShadUiRendersCachedMarketAndAppliesControlChanges()
    {
        var storage = new Storage(temp.FullName);
        storage.SaveMarket(SampleMarket.Create());
        storage.Save(new() { FilterMode = "advanced", Origin = 1 });
        var window = new MainWindow(storage);
        window.Show();
        Assert.Equal("+1,000", window.Plan.FindControl<TextBlock>("Profit")!.Text);
        var cargo = window.Plan.FindControl<NumericUpDown>("Cargo")!;
        cargo.Value = 3;
        Assert.Equal("+150", window.Plan.FindControl<TextBlock>("Profit")!.Text);
        Assert.Equal(3, storage.Load().Settings.Cargo);
        window.Plan.FindControl<ComboBox>("Systems")!.SelectedItem = "Pyro";
        Assert.Null(window.Plan.FindControl<ComboBox>("Terminals")!.SelectedItem);
        Assert.True(window.Plan.FindControl<ShadUI.Card>("EmptyCard")!.IsVisible);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void CargoAndBudgetKeepTheSelectedRouteWhileRoiResetsIt()
    {
        var settings = new Settings { FilterMode = "advanced", Origin = 1, SameSystem = false };
        var window = new MainWindow(new Storage(temp.FullName), (settings, SampleMarket.Create(), null));
        window.Show();
        var routes = window.Plan.FindControl<ListBox>("RouteList")!;
        var profit = window.Plan.FindControl<TextBlock>("Profit")!;
        routes.SelectedIndex = 1;
        window.Plan.FindControl<NumericUpDown>("Cargo")!.Value = 10;
        Assert.Equal("+500", profit.Text);
        window.Plan.FindControl<NumericUpDown>("Budget")!.Value = 500;
        Assert.Equal("+250", profit.Text);
        window.Plan.FindControl<NumericUpDown>("Roi")!.Value = 10;
        Assert.Equal(2, routes.ItemCount);
        Assert.Equal(0, routes.SelectedIndex);
        Assert.Equal("+500", profit.Text);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void AdvancedTerminalPickersUpdateTheRecommendationAndRememberThePair()
    {
        var storage = new Storage(temp.FullName);
        var market = SampleMarket.Create();
        market.Prices[1] = market.Prices[1] with { PriceBuy = 80 };
        storage.SaveMarket(market);
        storage.Save(new() { FilterMode = "advanced", Origin = 1 });
        var window = new MainWindow(storage);
        window.Show();
        var mode = window.Plan.FindControl<CheckBox>("BetweenTerminals")!;
        var systems = window.Plan.FindControl<ComboBox>("DestinationSystems")!;
        var orbits = window.Plan.FindControl<ComboBox>("DestinationOrbits")!;
        var terminals = window.Plan.FindControl<ComboBox>("DestinationTerminals")!;
        var recommendation = window.Plan.FindControl<ShadUI.Card>("Recommendation")!;
        mode.IsChecked = true;
        Assert.False(recommendation.IsVisible);
        Assert.False(window.Plan.FindControl<CheckBox>("SameSystem")!.IsVisible);
        systems.SelectedItem = "Stanton";
        orbits.SelectedIndex = 0;
        terminals.SelectedItem = market.Terminals[0];
        Assert.Equal("Choose two different terminals", window.Plan.FindControl<TextBlock>("EmptyTitle")!.Text);
        terminals.SelectedItem = market.Terminals[1];
        Assert.True(recommendation.IsVisible);
        Assert.Equal("Admin", window.Plan.FindControl<TextBlock>("SellAt")!.Text);
        window.Plan.FindControl<CheckBox>("BothDirections")!.IsChecked = true;
        Assert.Equal("Admin", window.Plan.FindControl<TextBlock>("BuyAt")!.Text);
        Assert.Equal("TDD", window.Plan.FindControl<TextBlock>("SellAt")!.Text);
        systems.SelectedItem = "Pyro";
        Assert.Null(terminals.SelectedItem);
        Assert.False(recommendation.IsVisible);
        orbits.SelectedIndex = 0;
        Assert.Equal("Far away", window.Plan.FindControl<TextBlock>("SellAt")!.Text);
        window.Stop();
        window.Close();

        var reopened = new MainWindow(storage);
        reopened.Show();
        Assert.True(reopened.Plan.FindControl<CheckBox>("BothDirections")!.IsChecked);
        Assert.Equal("Far away", reopened.Plan.FindControl<TextBlock>("SellAt")!.Text);
        reopened.Plan.FindControl<CheckBox>("BetweenTerminals")!.IsChecked = false;
        Assert.True(reopened.Plan.FindControl<CheckBox>("SameSystem")!.IsChecked);
        Assert.Equal("Admin", reopened.Plan.FindControl<TextBlock>("SellAt")!.Text);
        reopened.Stop();
        reopened.Close();
    }

    [AvaloniaTheory]
    [InlineData("", "", true)]
    [InlineData("/game/attributes.xml", "", false)]
    [InlineData("", "session-only", false)]
    public void StartingLocationCardOnlyAppearsWithoutTelemetrySetup(string profile, string passphrase, bool visible)
    {
        var settings = new Settings { TelemetryProfile = profile, SessionPassphrase = passphrase };
        var window = new MainWindow(new Storage(temp.FullName), (settings, SampleMarket.Create(), null));
        window.Show();
        Assert.Equal(visible, window.Plan.FindControl<ShadUI.Card>("EmptyCard")!.IsVisible);
        window.Stop();
        window.Close();
    }
}
