using Avalonia.Headless.XUnit;
using TradeFinder.Features.PriceReports;
using TradeFinder.Shared;
using Xunit;

namespace TradeFinder.Tests;

public class ImportViewModelTests
{
    [AvaloniaFact]
    public void EditingManualRowsInvalidatesReviewAndDuplicatesCannotBeApplied()
    {
        var model = new ImportViewModel(SampleMarket.Create(), 1);
        List<Observation>? result = null;
        model.Accepted += batch => result = batch;
        model.Add.Execute(null);
        var first = Assert.Single(model.Rows);
        first.Commodity = Assert.Single(first.Commodities);
        first.Amount = 130;
        model.Reviewed = true;
        first.Amount = 140;
        Assert.False(model.Reviewed);
        model.Apply.Execute(null);
        Assert.Null(result);

        model.Add.Execute(null);
        var second = model.Rows[1];
        second.Commodity = first.Commodity;
        second.Amount = 150;
        model.Reviewed = true;
        model.Apply.Execute(null);
        Assert.Contains("one price", model.Error);
        Assert.Null(result);

        second.Remove.Execute(null);
        Assert.False(model.Reviewed);
        Assert.Null(model.Error);
        model.Reviewed = true;
        model.Apply.Execute(null);
        var report = Assert.Single(result!);
        Assert.Equal(1, report.TerminalId);
        Assert.Equal(140, report.Price);
        Assert.Equal("buy", report.Side);
    }
}
