using System.Globalization;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TradeFinder.Shared;

namespace TradeFinder.Features.PriceReports;

public partial class ImportWindow : ShadUI.Window
{
    private record Commodity(int Id, string Name)
    {
        public override string ToString() => Name;
    }
    private record Entry(CheckBox Include, ComboBox Commodity, ComboBox Direction, NumericUpDown Amount);

    private readonly List<Entry> entries = [];
    private readonly Dictionary<int, string> catalog;
    private readonly Commodity[] commodities;
    private readonly Terminal[] terminals;
    private readonly CancellationTokenSource cancellation = new();
    private Scan? scan;
    private Context Mode => (Context)PanelType.SelectedIndex;
    private string Direction => Mode == Context.Inventory || Side.SelectedIndex == 1 ? "sell" : "buy";

    public ImportWindow() : this(new([], [], 0), 0) { }
    internal ImportWindow(Market market, int origin)
    {
        InitializeComponent();
        catalog = market.Catalog();
        commodities = catalog.Select(p => new Commodity(p.Key, p.Value)).OrderBy(c => c.Name).ToArray();
        terminals = market.AvailableTerminals();
        TerminalField.ItemsSource = terminals;
        TerminalField.SelectedItem = terminals.FirstOrDefault(t => t.Id == origin);
        Observed.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        PanelType.SelectionChanged += (_, _) => Rebuild();
        Side.SelectionChanged += (_, _) => Rebuild();
        TerminalField.SelectionChanged += (_, _) => Changed();
        Observed.TextChanged += (_, _) => Changed();
        Reviewed.IsCheckedChanged += (_, _) => Apply.IsEnabled = Reviewed.IsChecked == true;
        Closed += (_, _) =>
        {
            cancellation.Cancel();
            (Screenshot.Source as Bitmap)?.Dispose();
        };
    }

    private void Changed()
    {
        Reviewed.IsChecked = false;
        Error.Text = "";
    }

    private async void Browse(object? sender, RoutedEventArgs e)
    {
        var images = new FilePickerFileType("Screenshots") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp"] };
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "Choose a terminal screenshot", FileTypeFilter = [images] });
        if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
        Changed();
        scan = null;
        ClearRows();
        Result.IsVisible = false;
        Choose.IsEnabled = Reviewed.IsEnabled = Add.IsEnabled = false;
        Status.Text = "Reading screenshot locally…";
        try
        {
            if (new FileInfo(path).Length > 20 * 1024 * 1024) throw new InvalidDataException("Choose a screenshot under 20 MB.");
            using var stream = File.OpenRead(path);
            (Screenshot.Source as Bitmap)?.Dispose();
            Screenshot.Source = Bitmap.DecodeToHeight(stream, 360);
            Raw.Text = "";
            Result.IsVisible = true;
            scan = await Task.Run(() => Recognition.Read(path, cancellation.Token));
            if (cancellation.IsCancellationRequested) return;
            var text = string.Join(" ", scan.Words.Select(w => w.Text));
            Raw.Text = text;
            var match = terminals.OrderByDescending(t => t.Name.Length)
                .FirstOrDefault(t => text.Contains(t.Name, StringComparison.OrdinalIgnoreCase));
            if (match != null) TerminalField.SelectedItem = match;
            Rebuild();
        }
        catch (Exception ex)
        {
            Status.Text = $"OCR failed. {ex.Message} You can still add prices manually.";
        }
        finally { Choose.IsEnabled = Reviewed.IsEnabled = Add.IsEnabled = true; }
    }

    private void ClearRows()
    {
        entries.Clear();
        Rows.Children.Clear();
    }

    private void Rebuild()
    {
        Changed();
        Side.IsEnabled = Mode != Context.Inventory;
        if (scan == null) return;
        ClearRows();
        foreach (var detected in DetectionEngine.Detect(scan, catalog, Mode, Direction)) AddRow(detected);
        Status.Text = entries.Count == 0 ? "No known commodities found. Try a crop or add a price below." :
            "Unavailable items and uncertain prices start unchecked. Hover a row to inspect the recognized text.";
    }

    private void AddManual(object? sender, RoutedEventArgs e) => AddRow(null);

    private void AddRow(Detection? item)
    {
        Changed();
        var include = new CheckBox { IsChecked = item == null || item is { Price: > 0, Unavailable: false } };
        var commodity = new ComboBox
        {
            ItemsSource = commodities,
            PlaceholderText = "Commodity",
            SelectedItem = commodities.FirstOrDefault(c => c.Id == item?.Id)
        };
        var direction = new ComboBox { ItemsSource = new[] { "Buy", "Sell" }, SelectedIndex = (item?.Side ?? Direction) == "buy" ? 0 : 1 };
        var price = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 1_000_000_000_000,
            FormatString = "#,0.##",
            Value = item?.Price,
            PlaceholderText = "aUEC / SCU"
        };
        var remove = new Button { Classes = { "Ghost", "small" }, Content = "Remove" };
        var entry = new Entry(include, commodity, direction, price);
        entries.Add(entry);
        var row = new Grid { ColumnDefinitions = new("Auto,2*,*,1.4*,Auto"), ColumnSpacing = 8 };
        foreach (var field in new Control[] { include, commodity, direction, price, remove })
        {
            Grid.SetColumn(field, row.Children.Count);
            row.Children.Add(field);
        }
        var label = item == null ? "Manual" : item.Source + (item.Unavailable ? "  ·  Unavailable" : item.Price == null ? "  ·  Check price" : "");
        var card = new ShadUI.Card
        {
            Padding = new(12),
            Content = new StackPanel { Spacing = 6, Children = { new TextBlock { Classes = { "detail" }, Text = label }, row } }
        };
        if (item != null) ToolTip.SetTip(card, item.Evidence);
        Rows.Children.Add(card);
        include.IsCheckedChanged += (_, _) => Changed();
        commodity.SelectionChanged += (_, _) => Changed();
        direction.SelectionChanged += (_, _) => Changed();
        price.ValueChanged += (_, _) => Changed();
        remove.Click += (_, _) => { entries.Remove(entry); Rows.Children.Remove(card); Changed(); };
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();

    private void Save(object? sender, RoutedEventArgs e)
    {
        if (Reviewed.IsChecked != true || !Reviewed.IsEnabled) return;
        if (TerminalField.SelectedItem is not Terminal terminal)
        {
            Error.Text = "Choose the terminal for these prices.";
            return;
        }
        if (!DateTimeOffset.TryParseExact(Observed.Text, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal, out var time) || time > DateTimeOffset.Now.AddMinutes(1))
        {
            Error.Text = "Enter a past local time as yyyy-MM-dd HH:mm.";
            return;
        }
        List<Observation> batch = [];
        foreach (var row in entries.Where(r => r.Include.IsChecked == true))
        {
            if (row.Commodity.SelectedItem is not Commodity c || row.Amount.Value is not > 0)
            {
                Error.Text = "Select a commodity and a positive price for each included row.";
                return;
            }
            batch.Add(new(terminal.Id, c.Id, row.Direction.SelectedIndex == 0 ? "buy" : "sell",
                row.Amount.Value.Value, time.ToUnixTimeMilliseconds()));
        }
        if (batch.Count == 0) Error.Text = "Include at least one price.";
        else if (batch.DistinctBy(o => o.Key).Count() != batch.Count) Error.Text = "Keep one price per commodity and direction.";
        else Close(batch);
    }
}
