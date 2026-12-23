using Avalonia.Media.Imaging;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace TradeFinder.Features.PriceReports;

public partial class ImportWindow : ShadUI.Window
{
    private readonly ImportViewModel model;
    private readonly CancellationTokenSource cancellation = new();

    public ImportWindow() : this(new([], [], 0), 0) { }
    internal ImportWindow(Market market, int origin)
    {
        InitializeComponent();
        DataContext = model = new ImportViewModel(market, origin);
        model.Accepted += batch => Close(batch);
        Closed += (_, _) =>
        {
            cancellation.Cancel();
            cancellation.Dispose();
            (Screenshot.Source as Bitmap)?.Dispose();
        };
    }

    private async void Browse(object? sender, RoutedEventArgs e)
    {
        var images = new FilePickerFileType("Screenshots") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp"] };
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "Choose a terminal screenshot", FileTypeFilter = [images] });
        if (cancellation.IsCancellationRequested || files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
        Result.IsVisible = false;
        await model.ReadScreenshot(path, Preview, cancellation.Token);
    }

    private void Preview(string path)
    {
        using var stream = File.OpenRead(path);
        var image = Bitmap.DecodeToHeight(stream, 360);
        (Screenshot.Source as Bitmap)?.Dispose();
        Screenshot.Source = image;
        Result.IsVisible = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
