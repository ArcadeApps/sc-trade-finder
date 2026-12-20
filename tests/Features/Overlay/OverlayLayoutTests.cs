using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TradeFinder.Features.Overlay;
using TradeFinder.Features.Preferences;
using TradeFinder.Shared;
using Xunit;

namespace TradeFinder.Tests;

public class OverlayLayoutTests
{
    private static readonly Size Screen = new(800, 600);
    private static readonly Dictionary<string, Size> Sizes = new()
    {
        ["route"] = new(200, 100),
        ["location"] = new(200, 60),
        ["market"] = new(200, 60),
        ["cargo"] = new(200, 60)
    };

    [Theory]
    [InlineData("TopLeft", 0, 108)]
    [InlineData("TopCenter", 0, 108)]
    [InlineData("BottomRight", 500, 432)]
    [InlineData("CenterLeft", 216, 324)]
    [InlineData("Center", 216, 324)]
    public void SharedAnchorStacksAroundTheConfiguredEdgeOrCenter(string anchor, int first, int second)
    {
        var settings = new OverlaySettings();
        settings.Widgets["route"] = settings.Widgets["location"] = new(true, anchor, 0, 0);
        var placed = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Equal(first, placed["route"].Y);
        Assert.Equal(second, placed["location"].Y);
        Assert.Equal(0, settings.Widgets["location"].MarginY);
        settings.Widgets["route"] = settings.Widgets["route"] with { Enabled = false };
        var single = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Single(single);
        Assert.Equal(settings.Widgets["location"].Position(Screen, Sizes["location"]), single["location"].Position);
    }

    [Fact]
    public void ReversingAStackKeepsTheGroupAlignedToItsAnchor()
    {
        var settings = new OverlaySettings();
        settings.Widgets["location"] = new(true, "TopLeft", 40, 24);
        settings.AnchorStacks["TopLeft"] = new(StackDirection.Up, 12);
        var placed = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Equal(new Point(40, 24), placed["location"].Position);
        Assert.Equal(new Point(24, 96), placed["route"].Position);

        settings.Widgets["route"] = settings.Widgets["location"] = new(true, "BottomRight");
        settings.AnchorStacks["BottomRight"] = new(StackDirection.Down, 0);
        placed = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Equal(576, placed["location"].Bottom);
        Assert.Equal(placed["route"].Bottom, placed["location"].Top);
    }

    [Theory]
    [InlineData("TopLeft", StackDirection.Right, 24, 244)]
    [InlineData("TopLeft", StackDirection.Left, 244, 24)]
    [InlineData("TopRight", StackDirection.Left, 576, 356)]
    [InlineData("TopRight", StackDirection.Right, 356, 576)]
    [InlineData("Center", StackDirection.Right, 214, 434)]
    [InlineData("BottomCenter", StackDirection.Left, 434, 214)]
    public void HorizontalStacksPreserveVerticalMargins(string anchor, StackDirection direction, int first, int second)
    {
        var settings = new OverlaySettings();
        settings.Widgets["route"] = new(true, anchor, 24, 12);
        settings.Widgets["location"] = new(true, anchor, 24, 36);
        settings.AnchorStacks[anchor] = new(direction, 20);
        var placed = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Equal(first, placed["route"].X);
        Assert.Equal(second, placed["location"].X);
        foreach (var (id, rect) in placed)
            Assert.Equal(settings.Widgets[id].Position(Screen, rect.Size).Y, rect.Y);
    }

    [Fact]
    public void NarrowDisplayUsesTheOtherAxisWithoutChangingThePreference()
    {
        var settings = new OverlaySettings();
        settings.Widgets["location"] = new(true, "TopLeft");
        settings.AnchorStacks["TopLeft"] = new(StackDirection.Right, 10);
        var narrow = OverlayLayout.Arrange(settings, new(320, 600), Sizes);
        Assert.Equal(narrow["route"].Bottom + 10, narrow["location"].Top);
        var wide = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Equal(wide["route"].Right + 10, wide["location"].Left);
    }

    [AvaloniaFact]
    public void PreviewSharesStackSettingsByAnchorAndKeepsUnsavedChangesInTheDialog()
    {
        var settings = new Settings();
        settings.Overlay.Widgets["location"] = new(true, "TopLeft");
        var dialog = new SettingsWindow(settings);
        dialog.Show();
        var preview = dialog.FindControl<Canvas>("Preview")!;
        var route = preview.Children.Single(c => c.Tag as string == "route");
        var location = preview.Children.Single(c => c.Tag as string == "location");
        var order = dialog.FindControl<ComboBox>("StackOrder")!;
        var gap = dialog.FindControl<NumericUpDown>("StackGap")!;
        var options = dialog.FindControl<Grid>("StackOptions")!;
        var avoid = dialog.FindControl<CheckBox>("AvoidOverlap")!;
        Assert.Equal("Top to bottom", order.SelectedItem);
        Assert.Equal(8, gap.Value);
        order.SelectedItem = "Right to left";
        gap.Value = 18;
        Assert.Equal(Canvas.GetLeft(location) + location.Width + 18, Canvas.GetLeft(route));
        Assert.Empty(settings.Overlay.AnchorStacks);
        dialog.FindControl<ComboBox>("Widgets")!.SelectedIndex = 1;
        Assert.Equal("Right to left", order.SelectedItem);
        Assert.Equal(18, gap.Value);
        dialog.ApplyTo(settings);
        avoid.IsChecked = false;
        Assert.False(options.IsEnabled);
        Assert.Equal(Canvas.GetLeft(location), Canvas.GetLeft(route));
        avoid.IsChecked = true;
        gap.Value = 4;
        var anchor = dialog.FindControl<ComboBox>("Anchor")!;
        anchor.SelectedItem = "BottomLeft";
        Assert.Equal("Bottom to top", order.SelectedItem);
        Assert.Equal(8, gap.Value);
        anchor.SelectedItem = Widget.Free;
        Assert.False(options.IsVisible);
        dialog.Close();

        var temp = Directory.CreateTempSubdirectory("sc-tests-");
        try
        {
            var storage = new Storage(temp.FullName);
            storage.Save(settings);
            var saved = storage.Load().Settings.Overlay;
            Assert.Equal(new AnchorStack(StackDirection.Left, 18), saved.StackFor("TopLeft"));
            Assert.Equal(new AnchorStack(StackDirection.Up), saved.StackFor("BottomLeft"));
        }
        finally { temp.Delete(true); }
    }

    [Fact]
    public void SeparateMarginsStayPutAndNewCollisionsJoinTheStack()
    {
        var settings = new OverlaySettings();
        settings.Widgets["location"] = new(true, "TopLeft", 36, 24);
        settings.Widgets["cargo"] = new(true, "TopLeft", 24, 160);
        settings.Widgets["market"] = new(true, "TopLeft", 24, 440);
        var placed = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Equal(new Point(36, 132), placed["location"].Position);
        Assert.Equal(200, placed["cargo"].Top);
        Assert.Equal(440, placed["market"].Top);
        settings.AvoidOverlap = false;
        Assert.Equal(24, OverlayLayout.Arrange(settings, Screen, Sizes)["location"].Top);
    }

    [Fact]
    public void DifferentAnchorsStayFixedAndFreeWidgetUsesNearestClearSpace()
    {
        var settings = new OverlaySettings();
        settings.Widgets["route"] = new(true, Widget.Free) { X = 0, Y = 6 };
        settings.Widgets["location"] = new(true, "TopLeft", 0, 0);
        settings.Widgets["market"] = new(true, "TopRight", 500, 0);
        var placed = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Equal(new Point(0, 0), placed["location"].Position);
        Assert.Equal(new Point(100, 0), placed["market"].Position);
        Assert.Equal(new Point(0, 68), placed["route"].Position);
        Assert.Equal(6, settings.Widgets["route"].Y);

        settings.Widgets["location"] = settings.Widgets["location"] with { Enabled = false };
        settings.Widgets["market"] = settings.Widgets["market"] with { Enabled = false };
        Assert.Equal(30, OverlayLayout.Arrange(settings, Screen, Sizes)["route"].Top);
    }

    [Fact]
    public void MostRecentlyMovedFreeWidgetYieldsExceptDuringDragOrExplicitOverlap()
    {
        var settings = new OverlaySettings();
        settings.Widgets["route"] = settings.Widgets["location"] = new(true, Widget.Free) { X = 0, Y = 0 };
        settings.PlaceLast("route");
        var placed = OverlayLayout.Arrange(settings, Screen, Sizes);
        Assert.Equal(0, placed["location"].Top);
        Assert.Equal(68, placed["route"].Top);
        Assert.Equal(0, OverlayLayout.Arrange(settings, Screen, Sizes, "route")["route"].Top);
        settings.Widgets["route"] = settings.Widgets["route"] with { AllowOverlap = true };
        Assert.Equal(0, OverlayLayout.Arrange(settings.Normalize(), Screen, Sizes)["route"].Top);
        settings.Widgets["route"] = settings.Widgets["route"] with { AllowOverlap = false };
        settings.PlaceLast("location");
        Assert.Equal(108, OverlayLayout.Arrange(settings, Screen, Sizes)["location"].Top);
        // No clear space on a display this small. Keep both widgets on screen.
        Assert.Equal(0, OverlayLayout.Arrange(settings, new(200, 100), Sizes)["location"].Top);
    }

    [AvaloniaFact]
    public void OffscreenLayoutRemeasuresTheWholeStackBeforePositioningAnyLayer()
    {
        var settings = new OverlaySettings();
        settings.Widgets["location"] = new(true, "TopLeft");
        var text = new TextBlock { Text = "Waiting" };
        var route = new Border { Tag = "route", Width = 308, Child = new StackPanel { Children = { text } } };
        var location = new Border { Tag = "location", Width = 308, Height = 60 };
        var before = OverlayWindow.LayoutWidgets([location, route], 1.5, Screen, settings);
        text.Text = "Gold\nFrom mine to port\n1,200 aUEC";
        var after = OverlayWindow.LayoutWidgets([location, route], 1.5, Screen, settings);
        Assert.True(after[location].Position.Y > before[location].Position.Y);
        Assert.Equal(24 + route.Bounds.Height + 8, after[location].Position.Y);
    }
}
