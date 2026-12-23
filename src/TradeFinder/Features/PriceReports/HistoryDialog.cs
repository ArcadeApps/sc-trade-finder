namespace TradeFinder.Features.PriceReports;

public partial class HistoryDialog : ShadUI.Window
{
    public HistoryDialog() => InitializeComponent();
    internal HistoryDialog(HistoryViewModel model) : this() => DataContext = model;
}
