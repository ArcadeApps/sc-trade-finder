using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using LevelDB.Platform;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(TradeFinder.Tests.TestApp))]

namespace TradeFinder.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new());
}

public class DesktopTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-tests-");
    public void Dispose() => temp.Delete(true);

    [AvaloniaFact]
    public void ShadUiRendersCachedMarketAndAppliesControlChanges()
    {
        var storage = new Storage(temp.FullName);
        storage.SaveMarket(TradingTests.Example());
        storage.Save(new() { FilterMode = "advanced", Origin = 1 });
        var window = new MainWindow(storage);
        window.Show();
        Assert.Equal("+1,000", window.FindControl<TextBlock>("Profit")!.Text);
        var cargo = window.FindControl<NumericUpDown>("Cargo")!;
        cargo.Value = 3;
        Assert.Equal("+150", window.FindControl<TextBlock>("Profit")!.Text);
        Assert.Equal(3, storage.Load().Settings.Cargo);
        window.FindControl<ComboBox>("Systems")!.SelectedItem = "Pyro";
        Assert.Null(window.FindControl<ComboBox>("Terminals")!.SelectedItem);
        Assert.True(window.FindControl<ShadUI.Card>("EmptyCard")!.IsVisible);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void CargoAndBudgetKeepTheSelectedRouteWhileRoiResetsIt()
    {
        var settings = new Settings { FilterMode = "advanced", Origin = 1, SameSystem = false };
        var window = new MainWindow(new Storage(temp.FullName), (settings, TradingTests.Example(), null));
        window.Show();
        var routes = window.FindControl<ListBox>("RouteList")!;
        var profit = window.FindControl<TextBlock>("Profit")!;
        routes.SelectedIndex = 1;
        window.FindControl<NumericUpDown>("Cargo")!.Value = 10;
        Assert.Equal("+500", profit.Text);
        window.FindControl<NumericUpDown>("Budget")!.Value = 500;
        Assert.Equal("+250", profit.Text);
        window.FindControl<NumericUpDown>("Roi")!.Value = 10;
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
        var market = TradingTests.Example();
        market.Prices[1] = market.Prices[1] with { PriceBuy = 80 };
        storage.SaveMarket(market);
        storage.Save(new() { FilterMode = "advanced", Origin = 1 });
        var window = new MainWindow(storage);
        window.Show();
        var mode = window.FindControl<CheckBox>("BetweenTerminals")!;
        var systems = window.FindControl<ComboBox>("DestinationSystems")!;
        var orbits = window.FindControl<ComboBox>("DestinationOrbits")!;
        var terminals = window.FindControl<ComboBox>("DestinationTerminals")!;
        var recommendation = window.FindControl<ShadUI.Card>("Recommendation")!;
        mode.IsChecked = true;
        Assert.False(recommendation.IsVisible);
        Assert.False(window.FindControl<CheckBox>("SameSystem")!.IsVisible);
        systems.SelectedItem = "Stanton";
        orbits.SelectedIndex = 0;
        terminals.SelectedItem = market.Terminals[0];
        Assert.Equal("Choose two different terminals", window.FindControl<TextBlock>("EmptyTitle")!.Text);
        terminals.SelectedItem = market.Terminals[1];
        Assert.True(recommendation.IsVisible);
        Assert.Equal("Admin", window.FindControl<TextBlock>("SellAt")!.Text);
        window.FindControl<CheckBox>("BothDirections")!.IsChecked = true;
        Assert.Equal("Admin", window.FindControl<TextBlock>("BuyAt")!.Text);
        Assert.Equal("TDD", window.FindControl<TextBlock>("SellAt")!.Text);
        systems.SelectedItem = "Pyro";
        Assert.Null(terminals.SelectedItem);
        Assert.False(recommendation.IsVisible);
        orbits.SelectedIndex = 0;
        Assert.Equal("Far away", window.FindControl<TextBlock>("SellAt")!.Text);
        window.Stop();
        window.Close();

        var reopened = new MainWindow(storage);
        reopened.Show();
        Assert.True(reopened.FindControl<CheckBox>("BothDirections")!.IsChecked);
        Assert.Equal("Far away", reopened.FindControl<TextBlock>("SellAt")!.Text);
        reopened.FindControl<CheckBox>("BetweenTerminals")!.IsChecked = false;
        Assert.True(reopened.FindControl<CheckBox>("SameSystem")!.IsChecked);
        Assert.Equal("Admin", reopened.FindControl<TextBlock>("SellAt")!.Text);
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
        var window = new MainWindow(new Storage(temp.FullName), (settings, TradingTests.Example(), null));
        window.Show();
        Assert.Equal(visible, window.FindControl<ShadUI.Card>("EmptyCard")!.IsVisible);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void SettingsAreDraftsAndPriceReviewIsMandatory()
    {
        var s = new Settings();
        var dialog = new SettingsWindow(s);
        dialog.Show();
        dialog.FindControl<NumericUpDown>("OffsetX")!.Value = 80;
        Assert.Equal(24, s.Overlay.Widgets["route"].MarginX);
        dialog.ApplyTo(s);
        Assert.Equal(80, s.Overlay.Widgets["route"].MarginX);
        dialog.Close();
        var import = new ImportWindow(TradingTests.Example(), 1);
        import.Show();
        var apply = import.FindControl<Button>("Apply")!;
        Assert.False(apply.IsEnabled);
        import.FindControl<CheckBox>("Reviewed")!.IsChecked = true;
        Assert.True(apply.IsEnabled);
        import.FindControl<ComboBox>("PanelType")!.SelectedIndex = 2;
        Assert.False(apply.IsEnabled);
        Assert.False(import.FindControl<ComboBox>("Side")!.IsEnabled);
        import.Close();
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

    [Fact]
    public void SettingsAndCacheMigrateFromElectronWithoutModifyingSource()
    {
        var old = Path.Combine(temp.FullName, "settings.json");
        File.WriteAllText(old, JsonSerializer.Serialize(new
        {
            gameLogPath = Path.Combine(temp.FullName, "Game.log"),
            overlay = new { enabled = false, widgets = new { route = new { enabled = true, x = 50, y = 50 } } }
        }));
        var level = Directory.CreateDirectory(Path.Combine(temp.FullName, "Local Storage", "leveldb"));
        Assert.True(DB.Open(new() { CreateIfMissing = true }, level.FullName, out var db).IsOk);
        using (db)
        {
            void Write(string key, string json, bool unicode = false)
            {
                var value = (unicode ? Encoding.Unicode : Encoding.Latin1).GetBytes(json);
                var result = db!.Put(new(), Encoding.UTF8.GetBytes("_file://\0\u0001" + key),
                    new byte[] { unicode ? (byte)0 : (byte)1 }.Concat(value).ToArray());
                Assert.True(result.IsOk);
            }
            Write("budget", "650000");
            Write("filterMode", "\"advanced\"");
            Write("starSystem", "\"Stanton\"", true);
            Write("observations", """[{"commodityId":1,"terminalId":2,"price":300,"observedAt":10000,"side":"sell"}]""");
            Write("fontScale", "112.5");
            Write("market", """
                {"terminals":[{"id":1,"name":"TDD","star_system_name":"Stanton"}],
                 "prices":[{"id_terminal":1,"id_commodity":1,"commodity_name":"Gold","price_buy":"100.50"}],
                 "fetchedAt":1000}
                """);
        }
        var original = level.GetFiles().ToDictionary(f => f.Name, f => File.ReadAllBytes(f.FullName));
        var storage = new Storage(temp.FullName);
        var (s, market, error) = storage.Load();
        Assert.Null(error);
        Assert.Equal(650000, s.Budget);
        Assert.Equal("Stanton", s.StarSystem);
        Assert.Equal(112.5, s.Scale("body"));
        Assert.Equal(Path.Combine(temp.FullName, "user", "client", "0", "Profiles", "default", "attributes.xml"), s.TelemetryProfile);
        Assert.False(s.Overlay.Enabled);
        Assert.Equal("Center", s.Overlay.Widgets["route"].Anchor);
        Assert.Equal(24, s.Overlay.Widgets["route"].MarginX);
        Assert.Single(s.Observations);
        Assert.Equal("Gold", market!.Prices[0].CommodityName);
        Assert.Equal(100.50m, market.Prices[0].PriceBuy);
        Assert.Equal(original.Count, level.GetFiles().Length);
        foreach (var f in level.GetFiles()) Assert.Equal(original[f.Name], File.ReadAllBytes(f.FullName));
        s.Apply([new(2, 1, "sell", 400, 20000), new(1, 1, "buy", 100, 20000)]);
        storage.Save(s);
        var next = storage.Load();
        Assert.Equal([400m, 100m], next.Settings.Observations.Select(o => o.Price));
        Assert.Equal(1000, next.Market!.FetchedAt);
    }

    [Fact]
    public void UexResponsesAndCacheKeepTheirWireFormat()
    {
        var terminals = JsonSerializer.Deserialize("""
            {"status":"ok","data":[{"id":"7","name":"Admin","star_system_name":"Nyx","orbit_name":"Delamar"}]}
            """, MarketJson.Default.TerminalsResponse)!;
        var prices = JsonSerializer.Deserialize("""
            {"status":"ok","data":[{"id_terminal":"7","id_commodity":1,"commodity_name":"Gold","price_sell":"250.25"}]}
            """, MarketJson.Default.PricesResponse)!;
        Assert.Equal("ok", terminals.Status);
        Assert.Equal("""["Nyx","Delamar"]""", Assert.Single(terminals.Data).GetOrbit().Key);
        Assert.Equal(250.25m, Assert.Single(prices.Data).PriceSell);

        new Storage(temp.FullName).SaveMarket(new(terminals.Data, prices.Data, 1234));
        using var cache = JsonDocument.Parse(File.ReadAllText(Path.Combine(temp.FullName, "market.json")));
        Assert.Equal(1234, cache.RootElement.GetProperty("fetchedAt").GetInt64());
        Assert.Equal(7, cache.RootElement.GetProperty("prices")[0].GetProperty("id_terminal").GetInt32());
    }

    [AvaloniaFact]
    public void OverlayRequiresBothVisibilityAndAnEnabledWidget()
    {
        var settings = new OverlaySettings { Enabled = false };
        var overlay = new OverlayWindow(settings, _ => { });
        Assert.False(overlay.ShouldShow);

        settings.Enabled = true;
        overlay.Apply(settings);
        Assert.True(overlay.ShouldShow);
        overlay.Toggle();
        Assert.False(overlay.ShouldShow);
        overlay.Toggle();
        Assert.True(overlay.ShouldShow);

        var empty = settings.Normalize();
        foreach (var (key, widget) in empty.Widgets)
            empty.Widgets[key] = widget with { Enabled = false };
        overlay.Apply(empty);
        Assert.False(overlay.ShouldShow);
        overlay.Apply(settings);
        Assert.True(overlay.ShouldShow);
        overlay.Apply(settings with { Enabled = false });
        Assert.False(overlay.ShouldShow);
    }

    [AvaloniaFact]
    public void OffscreenWidgetResizesWhenRouteTextChanges()
    {
        var route = new TextBlock { Text = "Waiting" };
        var widget = new Border { Width = 308, Child = new StackPanel { Children = { route } } };
        var initial = OverlayWindow.LayoutWidget(widget, 1.5);
        Assert.Equal(462, initial.Width);
        route.Text = "Gold · 20 SCU\nDemo Mine → Demo Port\n1,200 aUEC";
        var trade = OverlayWindow.LayoutWidget(widget, 1.5);
        Assert.True(trade.Height > initial.Height);
        route.Text = "Waiting";
        Assert.Equal(initial, OverlayWindow.LayoutWidget(widget, 1.5));
    }

    [Fact]
    public void WidgetAnchorsUseSignedCenterOffsetsAndClampToDisplay()
    {
        Assert.Equal(9, Widget.Anchors.Length);
        foreach (var anchor in Widget.Anchors)
        {
            var widget = new Widget(true, anchor, -15, -20).Normalize("TopLeft");
            Assert.Equal(anchor.EndsWith("Center") ? -15 : 0, widget.MarginX);
            Assert.Equal(anchor.StartsWith("Center") ? -20 : 0, widget.MarginY);
            var position = widget.Position(new(800, 600), new(200, 150));
            Assert.InRange(position.X, 0, 600);
            Assert.InRange(position.Y, 0, 450);
        }
        Assert.Equal(new Point(0, 0), new Widget(true, "BottomRight", 1000, 1000).Position(new(50, 50), new(60, 60)));
        Assert.Equal(new Point(100, 150), new Widget(true, "Center", -50, 0).Position(new(400, 400), new(100, 100)));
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
