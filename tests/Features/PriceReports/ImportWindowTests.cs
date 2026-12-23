using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TradeFinder.Features.PriceReports;
using Xunit;

namespace TradeFinder.Tests;

public class ImportWindowTests
{
    [AvaloniaFact]
    public void ManualRowUsesInventoryDirectionAndEditingClearsReview()
    {
        var import = new ImportWindow(SampleMarket.Create(), 1);
        import.Show();
        import.FindControl<ComboBox>("PanelType")!.SelectedIndex = 2;
        import.FindControl<Button>("Add")!.Command!.Execute(null);
        import.UpdateLayout();

        var rows = import.FindControl<ItemsControl>("Rows")!;
        var row = Assert.IsType<PriceRowViewModel>(Assert.Single(rows.Items));
        var pickers = rows.GetLogicalDescendants().OfType<ComboBox>().ToArray();
        Assert.Equal(1, pickers[1].SelectedIndex);
        pickers[0].SelectedIndex = 0;
        Assert.Equal("Gold", row.Commodity?.Name);
        var reviewed = import.FindControl<CheckBox>("Reviewed")!;
        reviewed.IsChecked = true;
        Assert.Single(rows.GetLogicalDescendants().OfType<NumericUpDown>()).Value = 152;
        Assert.Equal(152, row.Amount);
        Assert.False(reviewed.IsChecked);
        import.Close();
    }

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
