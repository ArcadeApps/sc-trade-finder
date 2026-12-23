using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using ReactiveUI;
using TradeFinder.Shared;

namespace TradeFinder.Features.PriceReports;

internal sealed record Commodity(int Id, string Name)
{
    public override string ToString() => Name;
}

internal sealed class PriceRowViewModel : ReactiveObject
{
    public Commodity[] Commodities { get; }
    public bool Include { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public Commodity? Commodity { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public int Direction { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public decimal? Amount { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public string Label { get; }
    public string? Evidence { get; }
    public ICommand Remove { get; }

    public PriceRowViewModel(Commodity[] commodities, string direction, Detection? item, Action<PriceRowViewModel> remove)
    {
        Commodities = commodities;
        Include = item == null || item is { Price: > 0, Unavailable: false };
        Commodity = commodities.FirstOrDefault(c => c.Id == item?.Id);
        Direction = (item?.Side ?? direction) == "buy" ? 0 : 1;
        Amount = item?.Price;
        Label = item == null ? "Manual" : item.Source +
            (item.Unavailable ? "  ·  Unavailable" : item.Price == null ? "  ·  Check price" : "");
        Evidence = item?.Evidence;
        Remove = ReactiveCommand.Create(() => remove(this));
    }
}

internal sealed class ImportViewModel : ReactiveObject
{
    private readonly Dictionary<int, string> catalog;
    private readonly Commodity[] commodities;
    private Scan? scan;
    private Context Mode => (Context)PanelType;
    private string Direction => Mode == Context.Inventory || Side == 1 ? "sell" : "buy";

    public ObservableCollection<PriceRowViewModel> Rows { get; } = [];
    public Terminal[] Terminals { get; }
    public Terminal? Terminal { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public string? Observed { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public int PanelType { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public int Side { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public bool CanSelectSide => Mode != Context.Inventory;
    public bool Reviewed { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public bool Reading { get => field; private set => this.RaiseAndSetIfChanged(ref field, value); }
    public string? Raw { get => field; private set => this.RaiseAndSetIfChanged(ref field, value); }
    public string? Status { get => field; private set => this.RaiseAndSetIfChanged(ref field, value); }
    public string? Error { get => field; private set => this.RaiseAndSetIfChanged(ref field, value); }
    public ICommand Add { get; }
    public ICommand Apply { get; }
    public event Action<List<Observation>>? Accepted;

    public ImportViewModel(Market market, int origin)
    {
        catalog = market.Catalog();
        commodities = catalog.Select(p => new Commodity(p.Key, p.Value)).OrderBy(c => c.Name).ToArray();
        Terminals = market.AvailableTerminals();
        Terminal = Terminals.FirstOrDefault(t => t.Id == origin);
        Observed = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        Add = ReactiveCommand.Create(() => AddRow(null));
        Apply = ReactiveCommand.Create(Save);
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(Terminal) or nameof(Observed)) InvalidateReview();
            if (e.PropertyName is nameof(PanelType) or nameof(Side)) Rebuild();
        };
    }

    private void InvalidateReview()
    {
        Reviewed = false;
        Error = null;
    }

    public async Task ReadScreenshot(string path, Action<string> preview, CancellationToken token)
    {
        InvalidateReview();
        scan = null;
        Rows.Clear();
        Raw = null;
        Reading = true;
        Status = "Reading screenshot locally…";
        try
        {
            if (new FileInfo(path).Length > 20 * 1024 * 1024) throw new InvalidDataException("Choose a screenshot under 20 MB.");
            preview(path);
            var result = await Task.Run(() => Recognition.Read(path, token), token);
            if (token.IsCancellationRequested) return;
            LoadScan(result);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { Status = $"OCR failed. {ex.Message} You can still add prices manually."; }
        finally { Reading = false; }
    }

    internal void LoadScan(Scan result)
    {
        scan = result;
        Raw = string.Join(" ", scan.Words.Select(w => w.Text));
        Terminal = Terminals.OrderByDescending(t => t.Name.Length)
            .FirstOrDefault(t => Raw.Contains(t.Name, StringComparison.OrdinalIgnoreCase)) ?? Terminal;
        Rebuild();
    }

    private void Rebuild()
    {
        InvalidateReview();
        this.RaisePropertyChanged(nameof(CanSelectSide));
        if (scan == null) return;
        Rows.Clear();
        foreach (var detected in DetectionEngine.Detect(scan, catalog, Mode, Direction)) AddRow(detected);
        Status = Rows.Count == 0 ? "No known commodities found. Try a crop or add a price below." :
            "Unavailable items and uncertain prices start unchecked. Hover a row to inspect the recognized text.";
    }

    private void AddRow(Detection? item)
    {
        InvalidateReview();
        var row = new PriceRowViewModel(commodities, Direction, item, removed =>
        {
            Rows.Remove(removed);
            InvalidateReview();
        });
        row.PropertyChanged += (_, _) => InvalidateReview();
        Rows.Add(row);
    }

    private void Save()
    {
        if (!Reviewed || Reading) return;
        if (Terminal is not { } terminal)
        {
            Error = "Choose the terminal for these prices.";
            return;
        }
        if (!DateTimeOffset.TryParseExact(Observed, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal, out var time) || time > DateTimeOffset.Now.AddMinutes(1))
        {
            Error = "Enter a past local time as yyyy-MM-dd HH:mm.";
            return;
        }
        List<Observation> batch = [];
        foreach (var row in Rows.Where(r => r.Include))
        {
            if (row.Commodity is not { } c || row.Amount is not > 0)
            {
                Error = "Select a commodity and a positive price for each included row.";
                return;
            }
            batch.Add(new(terminal.Id, c.Id, row.Direction == 0 ? "buy" : "sell",
                row.Amount.Value, time.ToUnixTimeMilliseconds()));
        }
        if (batch.Count == 0) Error = "Include at least one price.";
        else if (batch.DistinctBy(o => o.Key).Count() != batch.Count) Error = "Keep one price per commodity and direction.";
        else Accepted?.Invoke(batch);
    }
}
