using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TradeFinder.Features.PriceReports;
using Xunit;

namespace TradeFinder.Tests;

public class ImportWindowTests
{
    [AvaloniaFact]
    public void PriceReviewIsMandatory()
    {
        var import = new ImportWindow(SampleMarket.Create(), 1);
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
}
