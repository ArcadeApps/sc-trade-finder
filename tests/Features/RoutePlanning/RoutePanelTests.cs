using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.Preferences;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;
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
        var window = TestApp.CreateWindow(storage);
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
    public void GalaxyModuleUpdatesTradeAndPersistsSeparatelyFromManualCargo()
    {
        var storage = new Storage(temp.FullName);
        var planner = new Planner(new Settings { Cargo = 23 });
        var market = SampleMarket.Create();
        market.Prices[0] = market.Prices[0] with { ScuBuy = 1000 };
        market.Prices[1] = market.Prices[1] with { ScuSell = 1000 };
        planner.SetMarket(market);
        var model = new RoutePanelViewModel(planner);
        var panel = new RoutePanel { DataContext = model };
        model.SettingsChanged += () => storage.Save(planner.Settings);
        var picker = panel.FindControl<ComboBox>("ShipModule")!;
        var moduleLabel = panel.FindControl<TextBlock>("ModuleLabel")!;
        var cargo = panel.FindControl<NumericUpDown>("Cargo")!;
        var reset = panel.FindControl<Button>("ResetCargo")!;
        var galaxy = new TelemetrySnapshot("Area18", VehicleClass: "RSI_Galaxy", VehicleName: "RSI Galaxy");
        planner.Detect(galaxy);
        model.Refresh();
        Assert.True(picker.IsVisible);
        Assert.True(moduleLabel.IsVisible);
        Assert.Equal("INSTALLED MODULE", moduleLabel.Text);
        Assert.Null(picker.SelectedItem);
        Assert.Equal(64, cargo.Value);
        picker.SelectedItem = picker.Items.OfType<CargoModule>().Single(m => m.Name == "Cargo");
        Assert.Equal(792, cargo.Value);
        Assert.Equal(792, planner.Active?.Quantity);
        cargo.Value = 300;
        Assert.Equal(300, planner.Active?.Quantity);
        Assert.True(reset.IsVisible);
        reset.Command!.Execute(null);
        Assert.Equal(792, cargo.Value);
        Assert.False(reset.IsVisible);
        planner.Detect(new("Area18"));
        model.Refresh();
        Assert.True(picker.IsVisible);
        Assert.Equal("LAST SHIP", panel.FindControl<TextBlock>("ShipLabel")!.Text);
        planner.Detect(new("Area18", VehicleClass: "DRAK_Cutlass_Black"));
        model.Refresh();
        Assert.False(picker.IsVisible);
        Assert.False(moduleLabel.IsVisible);
        Assert.Equal(46, cargo.Value);
        Assert.Equal(46, planner.Active?.Quantity);

        var reopened = new Planner(storage.Load().Settings);
        Assert.Equal(23, reopened.Cargo);
        reopened.Detect(galaxy);
        Assert.Equal("Cargo", reopened.Module?.Name);
        Assert.Equal(792, reopened.Cargo);
    }

    [AvaloniaTheory]
    [InlineData(588)]
    [InlineData(1068)]
    public void AdvancedFiltersAlignAcrossRowsWithAndWithoutCargoReset(int width)
    {
        var planner = new Planner(new Settings { FilterMode = "advanced", BetweenTerminals = true });
        planner.Detect(new("Area18", VehicleClass: "RSI_Galaxy", VehicleName: "RSI Galaxy"));
        var model = new RoutePanelViewModel(planner);
        var panel = new RoutePanel { DataContext = model };
        panel.LayoutSummary(width);
        model.Refresh();
        var window = new Window { Content = panel, Width = width, Height = 800 };
        window.Show();

        Rect Bounds(string name)
        {
            var field = panel.FindControl<Control>(name)!;
            return new Rect(field.TranslatePoint(default, panel)!.Value, field.Bounds.Size);
        }

        void AssertAligned(string first, string second)
        {
            var a = Bounds(first);
            var b = Bounds(second);
            Assert.Equal(a.Left, b.Left);
            Assert.Equal(a.Right, b.Right, tolerance: 1);
        }

        AssertAligned("Systems", "Cargo");
        AssertAligned("Orbits", "Budget");
        AssertAligned("Terminals", "Roi");
        Assert.Equal(Bounds("Cargo").Top, Bounds("Budget").Top);
        Assert.Equal(Bounds("Cargo").Top, Bounds("Roi").Top);
        AssertAligned("Terminals", "DestinationTerminals");
        AssertAligned("Terminals", "ShipModule");
        AssertAligned("ShipModule", "ModuleLabel");
        Assert.True(Bounds("ModuleLabel").Bottom < Bounds("ShipModule").Top);
        planner.SetCargo(30);
        model.Refresh();
        window.UpdateLayout();
        Assert.True(panel.FindControl<Button>("ResetCargo")!.IsVisible);
        AssertAligned("Terminals", "ShipModule");
        window.Close();
    }

    [AvaloniaFact]
    public void CargoAndBudgetKeepTheSelectedRouteWhileRoiResetsIt()
    {
        var settings = new Settings { FilterMode = "advanced", Origin = 1, SameSystem = false };
        var window = TestApp.CreateWindow(new Storage(temp.FullName), (settings, SampleMarket.Create(), null));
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
        Assert.Equal(10, settings.MinRoi);
        Assert.Equal(0, window.ViewModel.Plan.SelectedIndex);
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
        var window = TestApp.CreateWindow(storage);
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

        var reopened = TestApp.CreateWindow(storage);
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
        var window = TestApp.CreateWindow(new Storage(temp.FullName), (settings, SampleMarket.Create(), null));
        window.Show();
        Assert.Equal(visible, window.Plan.FindControl<ShadUI.Card>("EmptyCard")!.IsVisible);
        Assert.Equal(visible, window.Plan.FindControl<Button>("Setup")!.IsVisible);
        Assert.False(window.Plan.FindControl<Button>("Manual")!.IsVisible);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void SimpleModeOpensTelemetrySetupAndKeepsManualSelectionInAdvanced()
    {
        var settings = new Settings { FilterMode = "advanced", LocationMode = "auto", Origin = 1 };
        var window = TestApp.CreateWindow(new Storage(temp.FullName), (settings, SampleMarket.Create(), null));
        window.Show();
        var panel = window.Plan;
        var manual = panel.FindControl<Button>("Manual")!;
        var recommendation = panel.FindControl<ShadUI.Card>("Recommendation")!;
        Assert.True(manual.IsVisible);
        manual.Command!.Execute(null);
        Assert.True(recommendation.IsVisible);

        panel.FindControl<Button>("Simple")!.Command!.Execute(null);
        Assert.False(recommendation.IsVisible);
        Assert.False(panel.FindControl<Grid>("LocationRow")!.IsVisible);
        Assert.False(manual.IsVisible);
        Assert.Contains("Game Telemetry", panel.FindControl<TextBlock>("EmptyHint")!.Text);
        panel.FindControl<Button>("Setup")!.Command!.Execute(null);
        var dialog = Assert.IsType<SettingsWindow>(Assert.Single(window.OwnedWindows));
        Assert.Equal(0, dialog.FindControl<TabControl>("Tabs")!.SelectedIndex);
        dialog.Close();

        panel.FindControl<Button>("Advanced")!.Command!.Execute(null);
        Assert.True(recommendation.IsVisible);
        Assert.Equal(1, settings.Origin);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void SimpleModeUsesOnlyLiveMatchesAndOffersSetupOnCredentialErrors()
    {
        var planner = new Planner(new Settings { Origin = 1, TelemetryProfile = "/game/attributes.xml" });
        planner.SetMarket(SampleMarket.Create());
        var model = new RoutePanelViewModel(planner);
        var panel = new RoutePanel { DataContext = model };
        var setup = panel.FindControl<Button>("Setup")!;
        var manual = panel.FindControl<Button>("Manual")!;

        planner.Detect(new("Area18"));
        model.Refresh("Test");
        Assert.True(panel.FindControl<ShadUI.Card>("Recommendation")!.IsVisible);

        planner.Detect(new("Levski"));
        model.Refresh("Test");
        Assert.Null(planner.Origin);
        Assert.False(manual.IsVisible);
        Assert.False(setup.IsVisible);
        var hint = panel.FindControl<TextBlock>("EmptyHint")!.Text;
        Assert.Contains("Levski", hint);
        Assert.DoesNotContain("manually", hint);

        planner.Detect(new(Status: "Cannot read game profile", NeedsSetup: true));
        model.Refresh("Test");
        Assert.Null(planner.Active);
        Assert.True(panel.FindControl<ShadUI.Card>("EmptyCard")!.IsVisible);
        Assert.True(setup.IsVisible);
        Assert.False(manual.IsVisible);
    }
}
