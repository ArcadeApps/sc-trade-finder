using Avalonia;
using Avalonia.Controls;

namespace TradeFinder.Features.RoutePlanning;

public partial class RoutePanel : UserControl
{
    public RoutePanel() => InitializeComponent();

    internal void LayoutSummary(double width)
    {
        if (DataContext is not RoutePanelViewModel model) return;
        var settings = model.Planner.Settings;
        bool narrow = width < 820 || settings.Scale("profit") > 145;
        bool spinners = width >= 820 && settings.Scale("body") < 150;
        Cargo.ShowButtonSpinner = Budget.ShowButtonSpinner = Roi.ShowButtonSpinner = spinners;
        TableHint.IsVisible = !narrow;
        Grid.SetColumnSpan(Journey, narrow ? 2 : 1);
        Grid.SetColumn(ProfitPanel, narrow ? 0 : 1);
        Grid.SetColumnSpan(ProfitPanel, narrow ? 2 : 1);
        Grid.SetRow(ProfitPanel, narrow ? 1 : 0);
        ProfitPanel.Margin = new Thickness(0, narrow ? 16 : 0, 0, 0);
    }
}
