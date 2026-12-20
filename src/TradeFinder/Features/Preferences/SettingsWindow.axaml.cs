using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Features.Overlay;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

public partial class SettingsWindow : ShadUI.Window
{
    private readonly Dictionary<string, NumericUpDown> scales = [];
    private readonly string[] keys = OverlayWindow.Labels.Keys.ToArray();
    private readonly OverlaySettings draft;
    private bool updating;
    private string Key => keys[Widgets.SelectedIndex];
    private record Display(string Id, string Name, Size Size)
    {
        public override string ToString() => Name;
    }

    public SettingsWindow() : this(new Settings()) { }
    internal SettingsWindow(Settings settings, bool nativeWayland = false, Storage? storage = null,
        PluginCatalog? catalog = null)
    {
        InitializeComponent();
        storage ??= Storage.Default;
        plugins = catalog ?? new(storage);
        PluginPath.Text = storage.Plugins;
        enabledIds = settings.ActiveIds.ToHashSet();
        options = settings.PluginOptions.ToDictionary(p => p.Key, p => new Dictionary<string, string>(p.Value));
        secrets = settings.PluginSecrets.ToDictionary(p => p.Key, p => new Dictionary<string, string>(p.Value));
        PopulatePlugins();
        Experimental.IsVisible = OperatingSystem.IsLinux();
        Wayland.IsChecked = settings.ExperimentalWayland;
        Backend.Text = nativeWayland ? "Currently using Wayland." : "Currently using X11.";
        if (nativeWayland)
        {
            PassThrough.IsVisible = false;
            OverlayHelp.Text = "Wayland widgets are click-through. Toggle visibility from the tray.";
        }
        if (OperatingSystem.IsWindows())
        {
            PathField.PlaceholderText = @"…\StarCitizen\LIVE\user\client\0\Profiles\default\attributes.xml";
            OverlayHelp.Text = "Ctrl+Shift+Space toggles visibility. Ctrl+Shift+X toggles click-through. Double-click a widget to restore click-through.";
        }
        PathField.Text = settings.TelemetryProfile;
        Passphrase.Text = settings.SessionPassphrase;
        LiveBalance.IsChecked = settings.UseLiveBalance;
        draft = settings.Overlay.Normalize();
        Enabled.IsChecked = draft.Enabled;
        PassThrough.IsChecked = draft.ClickThrough;
        Alpha.Value = (decimal)draft.Opacity;
        Widgets.ItemsSource = OverlayWindow.Labels.Values.ToArray();
        Widgets.SelectedIndex = 0;
        Anchor.ItemsSource = Widget.Anchors;
        LoadDisplays(draft.DisplayId);
        Screens.Changed += OnScreensChanged;
        Closed += (_, _) => Screens.Changed -= OnScreensChanged;
        Monitor.SelectionChanged += (_, _) => Draw();
        Widgets.SelectionChanged += (_, _) => ShowPlacement();
        Anchor.SelectionChanged += (_, _) => Edit();
        OffsetX.ValueChanged += (_, _) => Edit();
        OffsetY.ValueChanged += (_, _) => Edit();
        ShowWidget.IsCheckedChanged += (_, _) => Edit();
        Alpha.ValueChanged += (_, _) => Draw();
        ShowPlacement();

        foreach (var (group, title) in new Dictionary<string, string>
        {
            ["body"] = "Main text and controls",
            ["headings"] = "Headings",
            ["supporting"] = "Supporting text and labels",
            ["profit"] = "Featured profit amount"
        })
        {
            var input = new NumericUpDown
            {
                Minimum = 80,
                Maximum = 200,
                Increment = 0.5m,
                Value = (decimal)settings.Scale(group),
                Width = 160,
                FormatString = "0.0"
            };
            scales[group] = input;
            DockPanel.SetDock(input, Dock.Right);
            Scales.Children.Add(new DockPanel
            {
                Children = { input,
                new TextBlock { Text = title, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center } }
            });
        }
    }

    internal static void ApplyFonts(Settings settings)
    {
        var resources = Application.Current!.Resources;
        resources["BodySize"] = 14 * settings.Scale("body") / 100;
        resources["HeadingSize"] = 20 * settings.Scale("headings") / 100;
        resources["PageSize"] = 28 * settings.Scale("headings") / 100;
        resources["DetailSize"] = 12 * settings.Scale("supporting") / 100;
        resources["ProfitSize"] = 34 * settings.Scale("profit") / 100;
    }

    private void OnScreensChanged(object? sender, EventArgs e) => LoadDisplays((Monitor.SelectedItem as Display)?.Id ?? draft.DisplayId);

    private void LoadDisplays(string id)
    {
        var primary = Screens.Primary ?? Screens.All.FirstOrDefault();
        static Size SizeOf(Avalonia.Platform.Screen? screen) =>
            screen == null ? new(1920, 1080) : new(screen.Bounds.Width / screen.Scaling, screen.Bounds.Height / screen.Scaling);
        List<Display> displays = [new("primary", "Follow primary monitor", SizeOf(primary))];
        foreach (var screen in Screens.All)
            displays.Add(new(OverlayWindow.ScreenId(screen), $"{screen.DisplayName ?? "Monitor"}  ·  {screen.Bounds.Width} × {screen.Bounds.Height}", SizeOf(screen)));
        if (displays.All(d => d.Id != id)) displays.Add(new(id, "Disconnected · using primary", SizeOf(primary)));
        Monitor.ItemsSource = displays;
        Monitor.SelectedItem = displays.First(d => d.Id == id);
    }

    private void ShowPlacement()
    {
        updating = true;
        var widget = draft.Widgets[Key];
        ShowWidget.IsChecked = widget.Enabled;
        Anchor.SelectedItem = widget.Anchor;
        SetLimits(widget.Anchor);
        OffsetX.Value = (decimal)widget.MarginX;
        OffsetY.Value = (decimal)widget.MarginY;
        updating = false;
        Draw();
    }

    private void SetLimits(string anchor)
    {
        OffsetX.Minimum = anchor.EndsWith("Left") || anchor.EndsWith("Right") ? 0 : -10000;
        OffsetY.Minimum = anchor.StartsWith("Top") || anchor.StartsWith("Bottom") ? 0 : -10000;
    }

    private void Edit()
    {
        if (updating || Anchor.SelectedItem is not string anchor) return;
        updating = true;
        SetLimits(anchor);
        draft.Widgets[Key] = new Widget(ShowWidget.IsChecked == true, anchor,
            (double)(OffsetX.Value ?? 0), (double)(OffsetY.Value ?? 0)).Normalize(anchor);
        updating = false;
        Draw();
    }

    private void Draw()
    {
        if (Monitor.SelectedItem is not Display display) return;
        Preview.Width = display.Size.Width;
        Preview.Height = display.Size.Height;
        Preview.Children.Clear();
        var size = new Size(display.Size.Width * 0.24, display.Size.Height * 0.17);
        foreach (var (id, widget) in draft.Widgets.OrderBy(x => x.Key == Key))
        {
            if (!widget.Enabled && id != Key) continue;
            var point = widget.Position(display.Size, size);
            var button = new Border
            {
                Width = size.Width,
                Height = size.Height,
                CornerRadius = new(18),
                Background = Brush.Parse(id == Key ? "#7551CF" : "#474158"),
                Opacity = widget.Enabled ? (double)(Alpha.Value ?? 90) / 100 : 0.45,
                Child = new Viewbox
                {
                    Margin = new(24),
                    Child = new TextBlock { Text = id.ToUpperInvariant(), FontWeight = FontWeight.SemiBold }
                }
            };
            button.PointerPressed += (_, _) => Widgets.SelectedIndex = Array.IndexOf(keys, id);
            Canvas.SetLeft(button, point.X);
            Canvas.SetTop(button, point.Y);
            Preview.Children.Add(button);
        }
    }

    private async void Browse(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "Choose Star Citizen profile attributes.xml",
            FileTypeFilter = [new("Game profile") { Patterns = ["attributes.xml"] }, FilePickerFileTypes.All]
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) PathField.Text = path;
    }

    private void Reset(object? sender, RoutedEventArgs e)
    {
        foreach (var input in scales.Values) input.Value = 100.5m;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close(false);
    private void Save(object? sender, RoutedEventArgs e)
    {
        if (enabledIds.Count == 0)
        {
            Error.Text = "Enable at least one market provider in Plugins.";
            return;
        }
        string path = PathField.Text?.Trim() ?? "";
        if (path.Length > 0 && (!Path.IsPathFullyQualified(path) || path.Contains((char)0) || path.Length > 4096 || Directory.Exists(path)))
        {
            Error.Text = "Enter an absolute path to attributes.xml or leave it empty.";
            return;
        }
        if (Passphrase.Text is { Length: > 0 } key && !TelemetryMonitor.Valid(key))
        {
            Error.Text = "Use up to 128 printable ASCII characters for the passphrase.";
            return;
        }
        draft.DisplayId = (Monitor.SelectedItem as Display)?.Id ?? "primary";
        draft.Opacity = (double)(Alpha.Value ?? 90);
        draft.Enabled = Enabled.IsChecked == true;
        draft.ClickThrough = PassThrough.IsChecked == true;
        Close(true);
    }

    internal void ApplyTo(Settings settings)
    {
        settings.EnableSources(enabledIds.ToArray());
        settings.PluginOptions = options;
        settings.PluginSecrets = secrets;
        settings.ExperimentalWayland = Wayland.IsChecked == true;
        settings.TelemetryProfile = PathField.Text?.Trim() ?? "";
        settings.SessionPassphrase = Passphrase.Text ?? "";
        settings.UseLiveBalance = LiveBalance.IsChecked == true;
        settings.Overlay = draft.Normalize();
        settings.FontScales = scales.ToDictionary(x => x.Key, x => (double)(x.Value.Value ?? 100.5m));
    }
}
