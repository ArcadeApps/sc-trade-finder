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
        File.WriteAllText(old, """{"gameLogPath":"/games/Game.log","overlay":{"enabled":false,"widgets":{"route":{"enabled":true,"x":50,"y":50}}}}""");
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
        Assert.Equal("/games/Game.log", s.GameLogPath);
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
