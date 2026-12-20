using System.Text.Json;
using TradeFinder.Features.PriceReports;
using Xunit;

namespace TradeFinder.Tests;

public class ImportTests
{
    private static readonly Dictionary<int, string> Catalog = new()
    { [1] = "Gold", [2] = "Laranite", [3] = "Gold Ore", [4] = "Agricium", [5] = "Nitrogen" };

    private static Word[] Line(string text, int x, int y) => text.Split(' ').Select(t =>
    {
        var start = x;
        x += 10 + t.Length * 10;
        return new Word(t, new(start, y, x - 10, y + 20));
    }).ToArray();

    private static List<Detection> Detect(Word[] words, Context context = Context.Station, string side = "buy") =>
        DetectionEngine.Detect(new(1600, words), Catalog, context, side);

    [Fact]
    public void FullTerminalSplitsPanelsAndFlagsUnavailableInventory()
    {
        var result = Detect([.. Line("Gold 12 SCU", 20, 100), .. Line("PRICE 1,200.50 aUEC", 20, 130),
            .. Line("Laranite CANNOT SELL", 20, 200), .. Line("Gold PRICE 1300 aUEC", 900, 100)], Context.Terminal);
        Assert.Equal(["sell", "sell", "buy"], result.Select(x => x.Side));
        Assert.Equal([1200.5m, null, 1300m], result.Select(x => x.Price));
        Assert.True(result[1].Unavailable);
        Assert.Equal("sell", Detect(Line("Gold", 900, 100), Context.Inventory).Single().Side);
        Assert.Equal("sell", Detect(Line("Gold", 20, 100), Context.Station, "sell").Single().Side);
    }

    [Fact]
    public void StockTotalsBalancesAndAmbiguousPricesAreExcluded()
    {
        var result = Detect([.. Line("Gold 32 SCU", 10, 100), .. Line("TOTAL 8,000.00 aUEC", 10, 130),
            .. Line("BALANCE 500,000.00 aUEC", 10, 160), .. Line("Laranite 15.00 SCU 60%", 10, 250),
            .. Line("Agricium 1200.00 1500.00", 10, 350)]);
        Assert.Equal(3, result.Count);
        Assert.All(result, item => Assert.Null(item.Price));
    }

    [Fact]
    public void UnitPriceColumnIgnoresStockAndNearbyRows()
    {
        var result = Detect([.. Line("PRICE", 600, 30), .. Line("Gold", 10, 100), .. Line("42", 400, 100),
            .. Line("1200", 600, 100), .. Line("Laranite", 10, 200), .. Line("2500", 600, 200)]);
        Assert.Equal([1200m, 2500m], result.Select(r => r.Price));
    }

    [Fact]
    public void WrappedNamesConflictsAndCloseRows()
    {
        var result = Detect([.. Line("GOLD", 20, 100), .. Line("ORE", 20, 130),
            .. Line("PRICE 1 234.50 UEC", 20, 160), .. Line("Laranite", 20, 190),
            .. Line("PRICE 2300 aUEC", 20, 220), .. Line("Gold PRICE 1300", 20, 250),
            .. Line("Gold PRICE 1200", 20, 280), .. Line("PRICE 999 aUEC", 20, 800)]);
        Assert.Equal([3, 2, 1], result.Select(r => r.Id));
        Assert.Equal([1234.5m, 2300m, null], result.Select(r => r.Price));
    }

    [Theory]
    [InlineData("Gold 18,500/5CU", 18500)]
    [InlineData("Gold ©3,300/5¢U", 3300)]
    [InlineData("Gold 18,500/SCU", 18500)]
    public void CurrencyAndScuGlyphs(string text, int price) =>
        Assert.Equal(price, Detect(Line(text, 20, 100)).Single().Price);

    [Fact]
    public void HurL2FixtureMatchesAllFivePricesAndOutOfStockFlags()
    {
        var scan = JsonSerializer.Deserialize<Scan>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "fixtures", "terminal-example-ocr.json")), JsonSerializerOptions.Web)!;
        var result = DetectionEngine.Detect(scan, new()
        {
            [1] = "Compboard",
            [2] = "Party Favors",
            [3] = "Marok Gem",
            [4] = "Laranite",
            [5] = "Nitrogen"
        }, Context.Terminal, "buy");
        Assert.Equal([1, 2, 3, 4, 5], result.Select(x => x.Id));
        Assert.Equal([27000m, 5000m, 60000m, 8500m, 3300m], result.Select(x => x.Price));
        Assert.Equal([true, false, true, false, false], result.Select(x => x.Unavailable));
    }

    [Fact]
    public async Task NativeOcrWhenSampleIsProvided()
    {
        var sample = Environment.GetEnvironmentVariable("SC_OCR_SAMPLE");
        Assert.SkipWhen(sample == null, "Set SC_OCR_SAMPLE to run the optional Tesseract integration test.");
        var scan = await Recognition.Read(sample!, TestContext.Current.CancellationToken);
        var item = Assert.Single(DetectionEngine.Detect(scan, Catalog, Context.Station, "buy"));
        Assert.Equal(1, item.Id);
        Assert.Equal(1200, item.Price);
    }
}
