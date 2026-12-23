using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TradeFinder.Features.Overlay;
using TradeFinder.Features.Preferences;
using TradeFinder.Shared;
using TradeFinder.Shell;
using Xunit;

namespace TradeFinder.Tests;

public class SettingsWindowTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-tests-");
    public void Dispose() => temp.Delete(true);

    [AvaloniaFact]
    public void RepeatedSavesApplyImmediatelyAndCloseDiscardsOnlyLaterEdits()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings();
        var window = TestApp.CreateWindow(storage, (settings, SampleMarket.Create(), null));
        window.Show();
        window.Plan.FindControl<Button>("Setup")!.Command!.Execute(null);
        var dialog = Assert.IsType<SettingsWindow>(Assert.Single(window.OwnedWindows));
        var tabs = dialog.FindControl<TabControl>("Tabs")!;
        tabs.SelectedIndex = 2;
        var widgets = dialog.FindControl<ComboBox>("Widgets")!;
        widgets.SelectedIndex = 1;
        var enabled = dialog.FindControl<CheckBox>("Enabled")!;
        var margin = dialog.FindControl<NumericUpDown>("OffsetX")!;
        var saved = dialog.FindControl<TextBlock>("Saved")!;
        var error = dialog.FindControl<TextBlock>("Error")!;
        void Save() => dialog.FindControl<Button>("SaveButton")!.Command!.Execute(null);

        enabled.IsChecked = false;
        margin.Value = 78;
        Save();
        Assert.True(dialog.IsVisible);
        Assert.True(saved.IsVisible);
        Assert.False(window.Overlay.ShouldShow);
        Assert.Equal(78, storage.Load().Settings.Overlay.Widgets["location"].MarginX);

        var path = dialog.FindControl<TextBox>("PathField")!;
        path.Text = "relative.xml";
        enabled.IsChecked = true;
        Save();
        Assert.False(saved.IsVisible);
        Assert.Contains("absolute path", error.Text);
        Assert.False(window.Overlay.ShouldShow);
        path.Text = "";
        margin.Value = 110;
        Save();
        Assert.True(saved.IsVisible);
        Assert.True(string.IsNullOrEmpty(error.Text));
        Assert.True(window.Overlay.ShouldShow);
        Assert.Equal(2, tabs.SelectedIndex);
        Assert.Equal(1, widgets.SelectedIndex);
        Assert.Same(dialog, Assert.Single(window.OwnedWindows));

        margin.Value = 200;
        dialog.FindControl<Button>("CloseButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(dialog.IsVisible);
        Assert.Equal(110, settings.Overlay.Widgets["location"].MarginX);
        Assert.Equal(110, storage.Load().Settings.Overlay.Widgets["location"].MarginX);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void FailedWriteCanBeRetriedWithoutClosingSettings()
    {
        var storage = new Storage(temp.FullName);
        var window = TestApp.CreateWindow(storage, (new Settings(), SampleMarket.Create(), null));
        window.Show();
        window.Plan.FindControl<Button>("Setup")!.Command!.Execute(null);
        var dialog = Assert.IsType<SettingsWindow>(Assert.Single(window.OwnedWindows));
        var save = dialog.FindControl<Button>("SaveButton")!;
        var saved = dialog.FindControl<TextBlock>("Saved")!;
        var error = dialog.FindControl<TextBlock>("Error")!;
        var blocked = Directory.CreateDirectory(Path.Combine(temp.FullName, "companion.json"));
        dialog.FindControl<CheckBox>("Enabled")!.IsChecked = false;
        save.Command!.Execute(null);
        Assert.False(window.Overlay.ShouldShow);
        Assert.False(saved.IsVisible);
        Assert.Contains("session only", error.Text);

        blocked.Delete();
        save.Command!.Execute(null);
        Assert.True(saved.IsVisible);
        Assert.True(string.IsNullOrEmpty(error.Text));
        Assert.False(storage.Load().Settings.Overlay.Enabled);
        dialog.Close();
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void SettingsAreDraftsUntilApplied()
    {
        var s = new Settings();
        var dialog = new SettingsWindow(s);
        dialog.Show();
        dialog.FindControl<NumericUpDown>("OffsetX")!.Value = 80;
        Assert.Equal(24, s.Overlay.Widgets["route"].MarginX);
        dialog.ViewModel.ApplyTo(s);
        Assert.Equal(80, s.Overlay.Widgets["route"].MarginX);
        dialog.Close();
    }

    [AvaloniaFact]
    public void DraggingInScaledPreviewMovesOnlyTheSelectedWidgetAndPersistsOnApply()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings();
        var dialog = new SettingsWindow(settings, storage: storage) { TitleBarAnimationEnabled = false };
        dialog.FindControl<TabControl>("Tabs")!.SelectedIndex = 2;
        dialog.Show();
        var preview = dialog.FindControl<Canvas>("Preview")!;
        var tile = preview.Children.Single(c => c.Tag as string == "location");
        var anchor = dialog.FindControl<ComboBox>("Anchor")!;
        var x = dialog.FindControl<NumericUpDown>("OffsetX")!;
        var y = dialog.FindControl<NumericUpDown>("OffsetY")!;
        var grab = new Point(tile.Width / 4, tile.Height / 4);
        var start = tile.TranslatePoint(grab, dialog)!.Value;
        dialog.MouseDown(start, MouseButton.Left);
        dialog.MouseUp(start, MouseButton.Left);
        Assert.Equal("BottomLeft", anchor.SelectedItem);

        start = tile.TranslatePoint(grab, dialog)!.Value;
        dialog.MouseDown(start, MouseButton.Left);
        dialog.MouseMove(start + new Point(1, 1), RawInputModifiers.LeftMouseButton);
        Assert.Equal("BottomLeft", anchor.SelectedItem);
        var target = preview.TranslatePoint(new Point((preview.Width - tile.Width) / 2,
            (preview.Height - tile.Height) / 4) + grab, dialog)!.Value;
        dialog.MouseMove(target, RawInputModifiers.LeftMouseButton);
        Assert.Equal(Widget.Free, anchor.SelectedItem);
        Assert.InRange(x.Value!.Value, 49.5m, 50.5m);
        Assert.InRange(y.Value!.Value, 24.5m, 25.5m);

        var outside = preview.TranslatePoint(new Point(preview.Width + 10, -10), dialog)!.Value;
        dialog.MouseMove(outside, RawInputModifiers.LeftMouseButton);
        dialog.MouseUp(outside, MouseButton.Left);
        dialog.MouseMove(start);
        Assert.Equal(100, x.Value);
        Assert.Equal(0, y.Value);
        Assert.Equal("BottomLeft", settings.Overlay.Widgets["location"].Anchor);
        dialog.ViewModel.ApplyTo(settings);
        dialog.Close();
        storage.Save(settings);
        var widgets = storage.Load().Settings.Overlay.Widgets;
        Assert.Equal(new Widget(true, Widget.Free) { X = 100, Y = 0 }, widgets["location"]);
        Assert.Equal(new Widget(true, "TopLeft"), widgets["route"]);
    }

    [AvaloniaFact]
    public void DroppingOnAnAnchorAvoidsItUnlessShiftIsHeld()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings();
        var dialog = new SettingsWindow(settings, storage: storage) { TitleBarAnimationEnabled = false };
        dialog.FindControl<TabControl>("Tabs")!.SelectedIndex = 2;
        dialog.Show();
        var preview = dialog.FindControl<Canvas>("Preview")!;
        var route = preview.Children.OfType<Border>().Single(c => c.Tag as string == "route");
        var location = preview.Children.OfType<Border>().Single(c => c.Tag as string == "location");
        var warning = dialog.FindControl<TextBlock>("OverlapWarning")!;
        var grab = new Point(100, 50);
        var target = route.TranslatePoint(grab, dialog)!.Value;
        foreach (var shift in new[] { false, true })
        {
            var modifiers = shift ? RawInputModifiers.Shift : RawInputModifiers.None;
            dialog.MouseDown(location.TranslatePoint(grab, dialog)!.Value, MouseButton.Left);
            dialog.MouseMove(target, modifiers | RawInputModifiers.LeftMouseButton);
            Assert.True(warning.IsVisible);
            Assert.NotNull(route.BorderBrush);
            Assert.NotNull(location.BorderBrush);
            dialog.MouseUp(target, MouseButton.Left, modifiers);
            Assert.False(warning.IsVisible);
            Assert.Equal(24, Canvas.GetTop(route));
            if (shift) Assert.InRange(Canvas.GetTop(location), 23, 25);
            else Assert.Equal(Canvas.GetTop(route) + route.Height + 8, Canvas.GetTop(location));
            dialog.UpdateLayout();
        }
        dialog.ViewModel.ApplyTo(settings);
        dialog.Close();
        storage.Save(settings);
        var saved = storage.Load().Settings.Overlay;
        Assert.True(saved.Widgets["location"].AllowOverlap);
        Assert.Equal("location", Assert.Single(saved.FreeOrder));
    }

    [AvaloniaFact]
    public void NormalDropSavesTheSnappedPositionEvenWhenLiveWidgetsAreShorter()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings();
        var dialog = new SettingsWindow(settings, storage: storage) { TitleBarAnimationEnabled = false };
        dialog.FindControl<TabControl>("Tabs")!.SelectedIndex = 2;
        dialog.Show();
        var preview = dialog.FindControl<Canvas>("Preview")!;
        var screen = new Size(preview.Width, preview.Height);
        var route = preview.Children.Single(c => c.Tag as string == "route");
        var location = preview.Children.Single(c => c.Tag as string == "location");
        var grab = new Point(100, 50);
        // The raw drop is closer to the right edge in the preview, but closer to
        // the bottom edge when Route only has one line of text.
        var target = route.TranslatePoint(grab + new Point(186, 0), dialog)!.Value;
        dialog.MouseDown(location.TranslatePoint(grab, dialog)!.Value, MouseButton.Left);
        dialog.MouseMove(target, RawInputModifiers.LeftMouseButton);
        dialog.MouseUp(target, MouseButton.Left);
        var snapped = Canvas.GetLeft(route) + route.Width + 8;
        Assert.Equal(snapped, Canvas.GetLeft(location), 3);
        var percent = dialog.FindControl<NumericUpDown>("OffsetX")!.Value;
        dialog.FindControl<ComboBox>("Widgets")!.SelectedIndex = 0;
        dialog.ViewModel.ApplyTo(settings);
        dialog.Close();

        storage.Save(settings);
        var saved = storage.Load().Settings.Overlay;
        var sizes = new Dictionary<string, Size> { ["route"] = new(308, 63), ["location"] = new(308, 63) };
        var live = OverlayLayout.Arrange(saved, screen, sizes);
        Assert.Equal(snapped, live["location"].Left, 3);
        Assert.InRange(live["location"].Top, 22, 27);
        Assert.Equal(snapped, saved.Widgets["location"].Position(screen, sizes["location"]).X, 3);
        Assert.Equal(Math.Round(snapped * 100 / (screen.Width - route.Width), 2), (double)percent!.Value, 2);
    }

    [AvaloniaFact]
    public void DifferentAnchorsWarnWithoutMovingAndAvoidanceCanBeDisabled()
    {
        var settings = new Settings();
        settings.Overlay.Widgets["location"] = new(true, "TopCenter", -800, 24);
        var dialog = new SettingsWindow(settings);
        dialog.Show();
        var warning = dialog.FindControl<TextBlock>("OverlapWarning")!;
        Assert.True(warning.IsVisible);
        dialog.FindControl<CheckBox>("AvoidOverlap")!.IsChecked = false;
        Assert.False(warning.IsVisible);
        Assert.True(settings.Overlay.AvoidOverlap);
        dialog.ViewModel.ApplyTo(settings);
        Assert.False(settings.Overlay.AvoidOverlap);
        Assert.Equal(-800, settings.Overlay.Widgets["location"].MarginX);
        dialog.Close();
    }

    [AvaloniaFact]
    public void FreeMarginsTrackOppositeEdgesAndKeepTheirPixelDistanceAfterReload()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings();
        var dialog = new SettingsWindow(settings, storage: storage);
        dialog.FindControl<TabControl>("Tabs")!.SelectedIndex = 2;
        dialog.Show();
        var anchor = dialog.FindControl<ComboBox>("Anchor")!;
        var margins = dialog.FindControl<Grid>("FreeMargins")!;
        var left = dialog.FindControl<NumericUpDown>("LeftMargin")!;
        var right = dialog.FindControl<NumericUpDown>("RightMargin")!;
        var top = dialog.FindControl<NumericUpDown>("TopMargin")!;
        var bottom = dialog.FindControl<NumericUpDown>("BottomMargin")!;
        var preview = dialog.FindControl<Canvas>("Preview")!;
        var route = preview.Children.Single(c => c.Tag as string == "route");
        Assert.False(margins.IsVisible);
        anchor.SelectedItem = Widget.Free;
        Assert.True(margins.IsVisible);
        left.Value = 173;
        top.Value = 212;
        Assert.Equal(173, Canvas.GetLeft(route));
        Assert.Equal(212, Canvas.GetTop(route));
        Assert.Equal(right.Maximum - 173, right.Value);
        Assert.Equal(bottom.Maximum - 212, bottom.Value);
        right.Value = 28;
        bottom.Value = 37;
        Assert.Equal(left.Maximum - 28, left.Value);
        Assert.Equal(top.Maximum - 37, top.Value);
        Assert.Equal(100 * (right.Maximum - 28) / right.Maximum,
            dialog.FindControl<NumericUpDown>("OffsetX")!.Value!.Value, 6);
        dialog.ViewModel.ApplyTo(settings);
        dialog.Close();
        storage.Save(settings);

        var saved = storage.Load().Settings;
        var widget = saved.Overlay.Widgets["route"];
        Assert.Equal(Widget.Free, widget.Anchor);
        Assert.Equal(new Point(1280 - 308 - 28, 720 - 63 - 37), widget.Position(new(1280, 720), new(308, 63)));
        Assert.Equal(default(Point), widget.Position(new(315, 70), new(308, 63)));
        var reopened = new SettingsWindow(saved, storage: storage);
        reopened.Show();
        Assert.Equal(28, reopened.FindControl<NumericUpDown>("RightMargin")!.Value);
        Assert.Equal(37, reopened.FindControl<NumericUpDown>("BottomMargin")!.Value);
        reopened.FindControl<NumericUpDown>("OffsetX")!.Value = 50;
        reopened.ViewModel.ApplyTo(saved);
        reopened.Close();
        widget = saved.Overlay.Widgets["route"];
        Assert.Equal(new Point(486, 620), widget.Position(new(1280, 720), new(308, 63)));
        Assert.Null(widget.MoveTo(new(50, 70), new(1280, 720), new(308, 63)).Vertical);
    }

    [AvaloniaFact]
    public void FreePositionFieldsSwitchBackToSavedPixelMargins()
    {
        var settings = new Settings();
        settings.Overlay.Widgets["cargo"] = new(false, "Center", -120, 200);
        var dialog = new SettingsWindow(settings);
        dialog.Show();
        dialog.FindControl<ComboBox>("Widgets")!.SelectedIndex = 2;
        var anchor = dialog.FindControl<ComboBox>("Anchor")!;
        var x = dialog.FindControl<NumericUpDown>("OffsetX")!;
        var y = dialog.FindControl<NumericUpDown>("OffsetY")!;
        anchor.SelectedItem = Widget.Free;
        Assert.Equal(0, x.Minimum);
        Assert.Equal(100, y.Maximum);
        x.Value = 15.75m;
        y.Value = 70;
        dialog.ViewModel.ApplyTo(settings);
        Assert.Equal(new Widget(false, Widget.Free, -120, 200) { X = 15.75, Y = 70 },
            settings.Overlay.Widgets["cargo"]);
        anchor.SelectedItem = "Center";
        Assert.Equal(-120, x.Value);
        Assert.Equal(200, y.Value);
        dialog.ViewModel.ApplyTo(settings);
        Assert.Equal(new Widget(false, "Center", -120, 200), settings.Overlay.Widgets["cargo"]);
        dialog.Close();
    }

    [AvaloniaFact]
    public void TelemetrySettingsPersistOnlyBaseFolderAndBudgetPreference()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings();
        var dialog = new SettingsWindow(settings);
        dialog.Show();
        var game = Path.Combine(temp.FullName, "StarCitizen");
        var live = Path.Combine(game, "LIVE");
        var folder = Directory.CreateDirectory(Path.Combine(live, "user", "client", "0", "Profiles", "default"));
        var profile = Path.Combine(folder.FullName, "attributes.xml");
        File.WriteAllText(profile, "");
        var path = dialog.FindControl<TextBox>("PathField")!;
        path.Text = profile;
        Assert.NotNull(dialog.ViewModel.Validate());
        path.Text = live;
        Assert.Contains("one level above", dialog.ViewModel.Validate());
        path.Text = game;
        Assert.Null(dialog.ViewModel.Validate());
        dialog.FindControl<TextBox>("Passphrase")!.Text = "session-only";
        dialog.FindControl<CheckBox>("LiveBalance")!.IsChecked = true;
        Assert.Empty(settings.SessionPassphrase);
        dialog.ViewModel.ApplyTo(settings);
        dialog.Close();
        Assert.Equal("session-only", settings.SessionPassphrase);
        storage.Save(settings);
        var json = File.ReadAllText(Path.Combine(temp.FullName, "companion.json"));
        Assert.DoesNotContain("session-only", json);
        Assert.DoesNotContain("gameLogPath", json);
        var saved = storage.Load().Settings;
        Assert.DoesNotContain("telemetryProfile", json);
        Assert.Equal(game, saved.GameBasePath);
        Assert.True(saved.UseLiveBalance);
        Assert.Empty(saved.SessionPassphrase);
    }

    [AvaloniaFact]
    public void OfflineGameFolderAllowsSessionPassphrase()
    {
        var settings = new Settings { GameBasePath = Path.Combine(temp.FullName, "Offline") };
        var draft = new SettingsViewModel(settings, new Storage(temp.FullName)) { Passphrase = "session-only" };
        Assert.Null(draft.Validate());
        draft.GameBasePath = Path.Combine(temp.FullName, "Missing");
        Assert.NotNull(draft.Validate());
    }

    [AvaloniaFact]
    public void WaylandIsOptInAndPreservesX11InputSettings()
    {
        var storage = new Storage(temp.FullName);
        File.WriteAllText(Path.Combine(temp.FullName, "companion.json"), """{"overlay":{"clickThrough":false}}""");
        var settings = storage.Load().Settings;
        var dialog = new SettingsWindow(settings);
        dialog.Show();
        var wayland = dialog.FindControl<CheckBox>("Wayland")!;
        Assert.False(wayland.IsChecked);
        wayland.IsChecked = true;
        Assert.False(settings.ExperimentalWayland);
        dialog.ViewModel.ApplyTo(settings);
        storage.Save(settings);
        dialog.Close();

        var saved = storage.Load().Settings;
        Assert.True(saved.ExperimentalWayland);
        var native = new SettingsWindow(saved, nativeWayland: true);
        native.Show();
        Assert.False(native.FindControl<CheckBox>("PassThrough")!.IsVisible);
        wayland = native.FindControl<CheckBox>("Wayland")!;
        Assert.True(wayland.IsChecked);
        wayland.IsChecked = false;
        native.ViewModel.ApplyTo(saved);
        native.Close();
        Assert.False(saved.ExperimentalWayland);
        Assert.False(saved.Overlay.ClickThrough);
    }

    private static SettingsWindow OpenAppearance(MainWindow window)
    {
        window.Plan.FindControl<Button>("Setup")!.Command!.Execute(null);
        var dialog = Assert.IsType<SettingsWindow>(Assert.Single(window.OwnedWindows));
        dialog.FindControl<TabControl>("Tabs")!.SelectedIndex = 3;
        dialog.UpdateLayout();
        return dialog;
    }

    private static void SaveAppearance(SettingsWindow dialog)
    {
        dialog.FindControl<Button>("SaveButton")!.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private static Dictionary<string, ColorPicker> Pickers(SettingsWindow dialog) =>
        dialog.GetVisualDescendants().OfType<ColorPicker>().ToDictionary(p => AutomationProperties.GetName(p)!);

    [AvaloniaFact]
    public void ColorsApplyOnSaveAndResetIndependentlyOfTextSize()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings { FontScales = { ["body"] = 110 } };
        var window = TestApp.CreateWindow(storage, (settings, SampleMarket.Create(), null));
        window.Show();
        var dialog = OpenAppearance(window);
        var profit = window.Plan.FindControl<TextBlock>("Profit")!;
        var pickers = Pickers(dialog);
        var gain = pickers["Profit and success messages"];
        Assert.False(gain.IsAlphaEnabled);

        gain.Color = Colors.Gold;
        pickers["Window background"].Color = Colors.DarkSlateBlue;
        pickers["Primary buttons and controls"].Color = Colors.Navy;
        pickers["Route highlights"].Color = Colors.Cyan;
        Assert.Empty(settings.Colors);
        Assert.Equal(Color.Parse("#64E2B1"), ((ISolidColorBrush)profit.Foreground!).Color);

        SaveAppearance(dialog);
        Assert.Equal(Colors.Gold, ((ISolidColorBrush)profit.Foreground!).Color);
        Assert.Equal(Colors.Cyan, ((ISolidColorBrush)window.Plan.FindControl<TextBlock>("Rank")!.Foreground!).Color);
        Assert.Equal(Colors.DarkSlateBlue, ((ISolidColorBrush)window.Background!).Color);
        var importLabel = window.FindControl<Button>("Import")!.GetVisualDescendants()
            .OfType<TextBlock>().Single(x => x.Text == "Import screenshot");
        Assert.Equal(Colors.White, ((ISolidColorBrush)importLabel.Foreground!).Color);
        Assert.Equal(Colors.Navy, ((ISolidColorBrush)window.FindControl<Button>("Import")!.Background!).Color);
        var saved = storage.Load().Settings;
        Assert.Equal("#FFD700", saved.Colors["ProfitColor"]);

        var save = dialog.FindControl<Button>("SaveButton")!;
        Assert.Equal(Colors.Navy, ((ISolidColorBrush)save.Background!).Color);
        Assert.Equal(Colors.White, ((ISolidColorBrush)save.Foreground!).Color);
        dialog.FindControl<Button>("ResetColorsButton")!.Command!.Execute(null);
        Assert.Equal(Color.Parse("#64E2B1"), gain.Color);
        Assert.Equal(Colors.Gold, ((ISolidColorBrush)profit.Foreground!).Color);
        SaveAppearance(dialog);
        Assert.Equal(Color.Parse("#64E2B1"), ((ISolidColorBrush)profit.Foreground!).Color);
        Assert.Equal(110, settings.Scale("body"));
        dialog.Close();
        window.Stop();
        window.Close();

        storage.Save(saved);
        var reopened = TestApp.CreateWindow(storage);
        reopened.Show();
        var restoredProfit = reopened.Plan.FindControl<TextBlock>("Profit")!;
        Assert.Equal(Colors.Gold, ((ISolidColorBrush)restoredProfit.Foreground!).Color);
        reopened.Stop();
        reopened.Close();
    }

    [AvaloniaFact]
    public void OverlaySizesPreviewPerWidgetAndPersistSeparatelyFromPlannerSizes()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings { FontScales = { ["body"] = 120 } };
        var window = TestApp.CreateWindow(storage, (settings, SampleMarket.Create(), null));
        window.Show();
        var dialog = OpenAppearance(window);
        var selector = dialog.FindControl<ComboBox>("SizeWidget")!;
        var title = dialog.FindControl<NumericUpDown>("OverlayTitleScale")!;
        var body = dialog.FindControl<NumericUpDown>("OverlayTextScale")!;
        var sample = dialog.FindControl<ContentControl>("OverlaySample")!;
        var route = dialog.FindControl<Canvas>("Preview")!.Children.Single(c => c.Tag as string == "route");
        var height = route.Height;
        var widget = Assert.IsType<OverlayWidget>(sample.Content);
        Assert.Equal(11, widget.Title.FontSize);
        Assert.Equal(14, widget.Body.FontSize);
        title.Value = 125.5m;
        body.Value = 175;
        Assert.Equal(13.805, widget.Title.FontSize, 3);
        Assert.Equal(24.5, widget.Body.FontSize);
        Assert.True(route.Height > height);
        Assert.Equal(100, settings.Overlay.Widgets["route"].TextScale);

        selector.SelectedIndex = 1;
        Assert.Equal(100, title.Value);
        Assert.Equal(100, body.Value);
        body.Value = 90;
        selector.SelectedIndex = 0;
        Assert.Equal(125.5m, title.Value);
        Assert.Equal(175, body.Value);
        dialog.FindControl<ComboBox>("Anchor")!.SelectedItem = Widget.Free;
        SaveAppearance(dialog);
        var saved = storage.Load().Settings.Overlay.Widgets;
        Assert.Equal(Widget.Free, saved["route"].Anchor);
        Assert.Equal(125.5, saved["route"].TitleScale);
        Assert.Equal(175, saved["route"].TextScale);
        Assert.Equal(90, saved["location"].TextScale);
        Assert.Equal(100, saved["cargo"].TextScale);

        dialog.FindControl<Button>("CopyOverlaySizesButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        SaveAppearance(dialog);
        Assert.All(settings.Overlay.Widgets.Values, w =>
        {
            Assert.Equal(125.5, w.TitleScale);
            Assert.Equal(175, w.TextScale);
        });
        dialog.FindControl<Button>("ResetOverlaySizesButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(height, route.Height);
        SaveAppearance(dialog);
        Assert.All(settings.Overlay.Widgets.Values, w =>
        {
            Assert.Equal(100, w.TitleScale);
            Assert.Equal(100, w.TextScale);
        });
        Assert.Equal(120, settings.Scale("body"));
        dialog.Close();
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void OverlayColorsPreviewLocallyAndSaveAndResetSeparately()
    {
        var storage = new Storage(temp.FullName);
        storage.Save(new Settings { Colors = { ["HighlightColor"] = "#00FFFF" } });
        var window = TestApp.CreateWindow(storage);
        window.Show();
        var dialog = OpenAppearance(window);
        var pickers = Pickers(dialog);
        var sample = dialog.FindControl<ContentControl>("OverlaySample")!;
        Assert.Equal(0.9, sample.Opacity);
        var widget = Assert.IsType<OverlayWidget>(sample.Content);
        var title = (ISolidColorBrush)Application.Current!.Resources["OverlayTitle"]!;
        Assert.Equal(Colors.Cyan, title.Color);
        Assert.Equal(Colors.Cyan, pickers["Widget titles"].Color);

        pickers["Widget titles"].Color = Colors.Gold;
        pickers["Widget text"].Color = Colors.Coral;
        pickers["Widget background"].Color = Colors.Navy;
        pickers["Widget border"].Color = Colors.Teal;
        dialog.FindControl<NumericUpDown>("Alpha")!.Value = 65;
        Assert.Equal(0.65, sample.Opacity);
        Assert.Equal(Colors.Gold, ((ISolidColorBrush)widget.Title.Foreground!).Color);
        Assert.Equal(Colors.Coral, ((ISolidColorBrush)widget.Body.Foreground!).Color);
        Assert.Equal(Colors.Navy, ((ISolidColorBrush)widget.Background!).Color);
        Assert.Equal(Colors.Teal, ((ISolidColorBrush)widget.BorderBrush!).Color);
        Assert.Equal(Colors.Cyan, title.Color);

        SaveAppearance(dialog);
        Assert.Equal(Colors.Gold, title.Color);
        var saved = storage.Load().Settings.Colors;
        Assert.Equal("#00FFFF", saved["HighlightColor"]);
        Assert.Equal("#FFD700", saved["OverlayTitleColor"]);
        Assert.Equal("#FF7F50", saved["OverlayTextColor"]);
        Assert.Equal("#000080", saved["OverlayBackgroundColor"]);
        Assert.Equal("#008080", saved["OverlayBorderColor"]);

        dialog.FindControl<Button>("ResetOverlayColorsButton")!.Command!.Execute(null);
        Assert.Equal(Colors.Cyan, pickers["Route highlights"].Color);
        Assert.Equal(Color.Parse("#BDA6FF"), pickers["Widget titles"].Color);
        Assert.Equal(Colors.White, pickers["Widget text"].Color);
        Assert.Equal(Colors.White, ((ISolidColorBrush)widget.Body.Foreground!).Color);
        Assert.Equal(Colors.Gold, title.Color);
        pickers["Widget titles"].Color = Colors.Orange;
        dialog.FindControl<Button>("ResetColorsButton")!.Command!.Execute(null);
        Assert.Equal(Colors.Orange, pickers["Widget titles"].Color);
        dialog.Close();
        Assert.Equal(Colors.Gold, title.Color);
        window.Stop();
        window.Close();
    }

    [AvaloniaFact]
    public void InvalidSavedColorsFallBackIndividually()
    {
        var settings = new Settings { Colors = { ["DetailColor"] = "#00000000", ["HeadingColor"] = "unknown",
            ["ProfitColor"] = "#abcdef" } };
        var dialog = new SettingsWindow(settings);
        dialog.ViewModel.ApplyTo(settings);
        Assert.Equal("#AAAABC", settings.Colors["DetailColor"]);
        Assert.Equal("#E5E5E5", settings.Colors["HeadingColor"]);
        Assert.Equal("#ABCDEF", settings.Colors["ProfitColor"]);
        dialog.Close();
    }

    [Theory]
    [InlineData(0, 80)]
    [InlineData(120.3, 120.5)]
    [InlineData(400, 200)]
    public void AppearanceClampsAndRounds(double input, double expected)
    {
        var s = new Settings();
        s.FontScales["body"] = input;
        Assert.Equal(expected, s.Scale("body"));
        Assert.Equal(100.5, s.Scale("profit"));
    }
}
