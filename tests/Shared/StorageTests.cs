using System.Text;
using System.Text.Json;
using LevelDB.Platform;
using TradeFinder.Shared;
using Xunit;

namespace TradeFinder.Tests;

public class StorageTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-tests-");
    public void Dispose() => temp.Delete(true);

    [Fact]
    public void SavedProfileMigratesToBaseFolderEvenWhenTheEnvironmentIsMissing()
    {
        var file = Path.Combine(temp.FullName, "companion.json");
        var profile = Path.Combine(temp.FullName, "PTU", "USER", "client", "0", "Profiles", "default", "attributes.xml");
        File.WriteAllText(file, JsonSerializer.Serialize(new { telemetryProfile = profile }));
        var storage = new Storage(temp.FullName);
        var settings = storage.Load().Settings;
        Assert.Equal(temp.FullName, settings.GameBasePath);
        storage.Save(settings);
        Assert.DoesNotContain("telemetryProfile", File.ReadAllText(file));
        Assert.Equal(temp.FullName, storage.Load().Settings.GameBasePath);
    }

    [Fact]
    public void SettingsAndCacheMigrateFromElectronWithoutModifyingSource()
    {
        var old = Path.Combine(temp.FullName, "settings.json");
        File.WriteAllText(old, JsonSerializer.Serialize(new
        {
            gameLogPath = Path.Combine(temp.FullName, "LIVE", "Game.log"),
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
        Assert.Equal(temp.FullName, s.GameBasePath);
        Assert.False(s.Overlay.Enabled);
        Assert.Equal("Center", s.Overlay.Widgets["route"].Anchor);
        Assert.Equal(24, s.Overlay.Widgets["route"].MarginX);
        Assert.Equal(100, s.Overlay.Widgets["route"].TitleScale);
        Assert.Equal(100, s.Overlay.Widgets["route"].TextScale);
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
}
