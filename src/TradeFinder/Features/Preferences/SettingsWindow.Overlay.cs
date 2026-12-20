using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using TradeFinder.Features.Overlay;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

public partial class SettingsWindow
{
    private readonly string[] keys = OverlayWindow.Labels.Keys.ToArray();
    private static readonly Dictionary<string, Size> TileSizes = OverlayWindow.Labels.Keys.ToDictionary(id => id, TileSize);
    private readonly OverlaySettings draft;
    private bool updating;
    private string Key => keys[Widgets.SelectedIndex];
    private record Display(string Id, string Name, Size Size)
    {
        public override string ToString() => Name;
    }

    private record Drag(IPointer Pointer, string Id, Point Start, Point Grab)
    {
        public bool Moving { get; set; }
    }

    private Drag? drag;

    private void InitializeOverlay()
    {
        Enabled.IsChecked = draft.Enabled;
        PassThrough.IsChecked = draft.ClickThrough;
        Alpha.Value = (decimal)draft.Opacity;
        AvoidOverlap.IsChecked = draft.AvoidOverlap;
        StackOptions.IsEnabled = draft.AvoidOverlap;
        AvoidOverlap.IsCheckedChanged += (_, _) =>
        {
            draft.AvoidOverlap = AvoidOverlap.IsChecked == true;
            StackOptions.IsEnabled = draft.AvoidOverlap;
            Draw();
        };
        Widgets.ItemsSource = OverlayWindow.Labels.Values.ToArray();
        Widgets.SelectedIndex = 0;
        Anchor.ItemsSource = Widget.Anchors.Append(Widget.Free).ToArray();
        StackOrder.ItemsSource = new[] { "Top to bottom", "Bottom to top", "Left to right", "Right to left" };
        StackOrder.SelectionChanged += (_, _) => EditStack();
        StackGap.ValueChanged += (_, _) => EditStack();
        LoadDisplays(draft.DisplayId);
        Screens.Changed += OnScreensChanged;
        Closed += (_, _) => Screens.Changed -= OnScreensChanged;
        Monitor.SelectionChanged += (_, _) => ShowPlacement();
        Widgets.SelectionChanged += (_, _) => ShowPlacement();
        Anchor.SelectionChanged += (_, _) => ChangeAnchor();
        OffsetX.ValueChanged += (_, _) => Edit(OffsetX);
        OffsetY.ValueChanged += (_, _) => Edit(OffsetY);
        foreach (var margin in new[] { LeftMargin, RightMargin, TopMargin, BottomMargin })
            margin.ValueChanged += (_, _) => EditMargin(margin);
        ShowWidget.IsCheckedChanged += (_, _) =>
        {
            if (updating) return;
            draft.Widgets[Key] = draft.Widgets[Key] with { Enabled = ShowWidget.IsChecked == true };
            Draw();
        };
        Alpha.ValueChanged += (_, _) => Draw();
        foreach (var id in keys)
        {
            var tile = new Border
            {
                Tag = id, BorderThickness = new(8), CornerRadius = new(14), Cursor = new Cursor(StandardCursorType.SizeAll),
                Child = new Viewbox
                {
                    Margin = new(8),
                    Child = new TextBlock { Text = id.ToUpperInvariant(), FontWeight = FontWeight.SemiBold }
                }
            };
            tile.PointerPressed += StartDrag;
            Preview.Children.Add(tile);
        }
        Preview.PointerMoved += MoveWidget;
        Preview.PointerReleased += FinishDrag;
        Preview.PointerCaptureLost += (_, _) =>
        {
            drag = null;
            Draw();
        };
        ShowPlacement();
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
        var free = widget.Anchor == Widget.Free;
        FreeMargins.IsVisible = free;
        StackOptions.IsVisible = !free;
        if (!free)
        {
            var stack = draft.StackFor(widget.Anchor);
            StackOrder.SelectedIndex = (int)stack.Direction;
            StackGap.Value = (decimal)stack.Gap;
        }
        ShowWidget.IsChecked = widget.Enabled;
        Anchor.SelectedItem = widget.Anchor;
        LabelX.Text = free ? "HORIZONTAL POSITION  ·  %" : "HORIZONTAL MARGIN  ·  PX";
        LabelY.Text = free ? "VERTICAL POSITION  ·  %" : "VERTICAL MARGIN  ·  PX";
        OffsetX.Minimum = !free && widget.Anchor.EndsWith("Center") ? -10000 : 0;
        OffsetY.Minimum = !free && widget.Anchor.StartsWith("Center") ? -10000 : 0;
        OffsetX.Maximum = OffsetY.Maximum = free ? 100 : 10000;
        ShowCoordinates(widget);
        updating = false;
        Draw();
    }

    private void EditStack()
    {
        if (updating || StackOrder.SelectedIndex < 0 || StackGap.Value is not decimal gap) return;
        var anchor = draft.Widgets[Key].Anchor;
        if (anchor == Widget.Free) return;
        draft.AnchorStacks[anchor] = new((StackDirection)StackOrder.SelectedIndex, (double)gap);
        Draw();
    }

    private void ShowCoordinates(Widget widget)
    {
        if (widget.Anchor != Widget.Free)
        {
            OffsetX.Value = (decimal)widget.MarginX;
            OffsetY.Value = (decimal)widget.MarginY;
            return;
        }
        if (Monitor.SelectedItem is not Display display) return;
        var size = TileSizes[Key];
        var position = widget.Position(display.Size, size);
        ShowAxis(OffsetX, LeftMargin, RightMargin, display.Size.Width - size.Width, position.X, widget.X, widget.Horizontal);
        ShowAxis(OffsetY, TopMargin, BottomMargin, display.Size.Height - size.Height, position.Y, widget.Y, widget.Vertical);
    }

    private static void ShowAxis(NumericUpDown percentage, NumericUpDown start, NumericUpDown end,
        double space, double offset, double? percent, FreeMargin? margin)
    {
        start.Maximum = end.Maximum = (decimal)Math.Max(0, space);
        start.Value = (decimal)offset;
        end.Value = end.Maximum - start.Value;
        start.FontWeight = margin is { FromEnd: false } ? FontWeight.Bold : FontWeight.Normal;
        end.FontWeight = margin is { FromEnd: true } ? FontWeight.Bold : FontWeight.Normal;
        percentage.Value = (decimal)(percent ?? (space > 0 ? 100 * offset / space : 0));
    }

    private void EditMargin(NumericUpDown margin)
    {
        if (updating || margin.Value is not decimal value) return;
        var widget = draft.Widgets[Key];
        if (widget.Anchor != Widget.Free) return;
        var edge = new FreeMargin((double)value, margin == RightMargin || margin == BottomMargin);
        draft.Widgets[Key] = margin == LeftMargin || margin == RightMargin
            ? widget with { X = null, Horizontal = edge, AllowOverlap = false }
            : widget with { Y = null, Vertical = edge, AllowOverlap = false };
        draft.PlaceLast(Key);
        ShowPlacement();
    }

    private void ChangeAnchor()
    {
        if (updating || Anchor.SelectedItem is not string anchor || Monitor.SelectedItem is not Display display) return;
        var widget = draft.Widgets[Key];
        if (anchor == Widget.Free)
        {
            var tile = Preview.Children[Widgets.SelectedIndex];
            var point = new Point(Canvas.GetLeft(tile), Canvas.GetTop(tile));
            draft.Widgets[Key] = widget.MoveTo(point, display.Size, TileSizes[Key]);
            draft.PlaceLast(Key);
        }
        else draft.Widgets[Key] = (widget with { Anchor = anchor }).Normalize(anchor);
        ShowPlacement();
    }

    private void Edit(NumericUpDown input)
    {
        if (updating || input.Value is not decimal value) return;
        var widget = draft.Widgets[Key];
        if (widget.Anchor == Widget.Free)
        {
            draft.PlaceLast(Key);
            draft.Widgets[Key] = input == OffsetX
                ? widget with { X = (double)value, Horizontal = null, AllowOverlap = false }
                : widget with { Y = (double)value, Vertical = null, AllowOverlap = false };
        }
        else
        {
            draft.Widgets[Key] = input == OffsetX
                ? widget with { MarginX = (double)value }
                : widget with { MarginY = (double)value };
        }
        updating = true;
        ShowCoordinates(draft.Widgets[Key]);
        updating = false;
        Draw();
    }

    private void StartDrag(object? sender, PointerPressedEventArgs e)
    {
        if (drag != null || sender is not Border { Tag: string id } tile ||
            !e.GetCurrentPoint(Preview).Properties.IsLeftButtonPressed) return;
        Widgets.SelectedIndex = Array.IndexOf(keys, id);
        var origin = new Point(Canvas.GetLeft(tile), Canvas.GetTop(tile));
        drag = new(e.Pointer, id, e.GetPosition(this), e.GetPosition(Preview) - origin);
        e.Pointer.Capture(Preview);
        e.Handled = true;
    }

    private void MoveWidget(object? sender, PointerEventArgs e)
    {
        if (drag?.Pointer != e.Pointer || drag.Id != Key || Monitor.SelectedItem is not Display display) return;
        // Check the click tolerance in window units, independent of preview scale.
        var delta = e.GetPosition(this) - drag.Start;
        if (!drag.Moving && Math.Abs(delta.X) < 3 && Math.Abs(delta.Y) < 3) return;
        if (!drag.Moving) draft.PlaceLast(Key);
        drag.Moving = true;
        var widget = draft.Widgets[Key];
        var moved = widget.MoveTo(e.GetPosition(Preview) - drag.Grab, display.Size, TileSizes[Key]);
        draft.Widgets[Key] = moved;
        if (widget.Anchor != Widget.Free) ShowPlacement();
        else
        {
            updating = true;
            ShowCoordinates(moved);
            updating = false;
            Draw();
        }
        e.Handled = true;
    }

    private void FinishDrag(object? sender, PointerReleasedEventArgs e)
    {
        if (drag?.Pointer != e.Pointer) return;
        if (drag.Moving && drag.Id == Key && draft.AvoidOverlap && Monitor.SelectedItem is Display display)
        {
            var id = drag.Id;
            var widget = draft.Widgets[id];
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                draft.Widgets[id] = widget with { AllowOverlap = true };
            else if (widget.Enabled)
            {
                // Commit the preview's snap. Shorter live text could otherwise make
                // a different side of the obstacle closer to the raw drop point.
                var placed = OverlayLayout.Arrange(draft, display.Size, TileSizes);
                draft.Widgets[id] = widget.MoveTo(placed[id].Position, display.Size, TileSizes[id]);
                updating = true;
                ShowCoordinates(draft.Widgets[id]);
                updating = false;
            }
        }
        e.Pointer.Capture(null);
    }

    // Reserve room for typical expanded content. Live widgets use measured heights.
    private static Size TileSize(string id) =>
        new(OverlayWindow.WidgetWidth, id switch { "route" => 136, "location" => 116, _ => 96 });

    private static readonly IBrush SelectedTile = Brush.Parse("#7551CF");
    private static readonly IBrush OtherTile = Brush.Parse("#474158");

    private void Draw()
    {
        var opacity = (double)(Alpha.Value ?? 90) / 100;
        OverlaySample.Opacity = opacity;
        if (Monitor.SelectedItem is not Display display) return;
        Preview.Width = display.Size.Width;
        Preview.Height = display.Size.Height;
        var moving = drag is { Moving: true } ? drag.Id : null;
        var placed = OverlayLayout.Arrange(draft, display.Size, TileSizes, moving);
        var conflicts = ShowConflicts(placed, moving);
        foreach (var tile in Preview.Children.OfType<Border>())
        {
            var id = (string)tile.Tag!;
            var widget = draft.Widgets[id];
            tile.IsVisible = widget.Enabled || id == Key;
            tile.ZIndex = id == Key ? 1 : 0;
            var size = TileSizes[id];
            tile.BorderBrush = conflicts.Contains(id) ? OverlapWarning.Foreground : null;
            tile.Width = size.Width;
            tile.Height = size.Height;
            tile.Background = id == Key ? SelectedTile : OtherTile;
            tile.Opacity = widget.Enabled ? opacity : 0.45;
            var point = placed.TryGetValue(id, out var rect) ? rect.Position : widget.Position(display.Size, size);
            Canvas.SetLeft(tile, point.X);
            Canvas.SetTop(tile, point.Y);
        }
    }

    private HashSet<string> ShowConflicts(Dictionary<string, Rect> placed, string? moving)
    {
        var conflicts = new HashSet<string>();
        if (draft.AvoidOverlap)
        {
            foreach (var (id, rect) in placed)
            foreach (var (other, bounds) in placed)
            {
                if (id == other || !rect.Intersects(bounds)) continue;
                if (id != moving && other != moving &&
                    (draft.Widgets[id].AllowOverlap || draft.Widgets[other].AllowOverlap)) continue;
                conflicts.Add(id);
            }
        }
        OverlapWarning.IsVisible = conflicts.Count > 0;
        OverlapWarning.Text = moving != null && conflicts.Contains(moving)
            ? "Release to find the nearest free space, or hold Shift to overlap."
            : "Widgets overlap. Adjust the highlighted widgets’ margins or positions.";
        return conflicts;
    }
}
