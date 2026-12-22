using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TradeFinder.Features.Overlay;
using TradeFinder.Shared;
using Xunit;

namespace TradeFinder.Tests;

public class OverlayTests
{
    [AvaloniaFact]
    public void OverlayRequiresBothVisibilityAndAnEnabledWidget()
    {
        var settings = new OverlaySettings { Enabled = false };
        var overlay = new OverlayWindow(settings, _ => { });
        Assert.False(overlay.ShouldShow);

        settings.Enabled = true;
        overlay.Apply(settings);
        Assert.True(overlay.ShouldShow);
        overlay.Toggle();
        Assert.False(overlay.ShouldShow);
        overlay.Toggle();
        Assert.True(overlay.ShouldShow);

        var empty = settings.Normalize();
        foreach (var (key, widget) in empty.Widgets)
            empty.Widgets[key] = widget with { Enabled = false };
        overlay.Apply(empty);
        Assert.False(overlay.ShouldShow);
        overlay.Apply(settings);
        Assert.True(overlay.ShouldShow);
        overlay.Apply(settings with { Enabled = false });
        Assert.False(overlay.ShouldShow);
    }

    [AvaloniaFact]
    public void OffscreenWidgetResizesWhenRouteTextChanges()
    {
        var route = new TextBlock { Text = "Waiting" };
        var widget = new Border { Width = 308, Child = new StackPanel { Children = { route } } };
        var initial = OverlayWindow.LayoutWidget(widget, 1.5);
        Assert.Equal(462, initial.Width);
        route.Text = "Gold · 20 SCU\nDemo Mine → Demo Port\n1,200 aUEC";
        var trade = OverlayWindow.LayoutWidget(widget, 1.5);
        Assert.True(trade.Height > initial.Height);
        route.Text = "Waiting";
        Assert.Equal(initial, OverlayWindow.LayoutWidget(widget, 1.5));
    }

    [Fact]
    public void WidgetSizesClampAndRoundForAnchoredAndFreeWidgets()
    {
        var settings = new OverlaySettings();
        settings.Widgets["route"] = new(true, "TopLeft") { TitleScale = 0, TextScale = 250 };
        settings.Widgets["location"] = new(true, Widget.Free) { TitleScale = 99.3, TextScale = 150.1 };
        var widgets = settings.Normalize().Widgets;
        Assert.Equal(80, widgets["route"].TitleScale);
        Assert.Equal(200, widgets["route"].TextScale);
        Assert.Equal(99.5, widgets["location"].TitleScale);
        Assert.Equal(150, widgets["location"].TextScale);
    }

    [Fact]
    public void FreePositionScalesWithAvailableSpaceAndClampsAtEveryEdge()
    {
        var widget = new Widget(true, "TopRight").MoveTo(new(125, 300), new(800, 600), new(300, 200));
        Assert.Equal(new Point(125, 300), widget.Position(new(800, 600), new(300, 200)));
        Assert.Equal(new Point(350, 600), widget.Position(new(1600, 900), new(200, 100)));
        Assert.Equal(default(Point), widget.Position(new(100, 100), new(300, 200)));

        var edge = (widget with { X = -10, Y = 130 }).Normalize("TopRight");
        Assert.Equal(new Point(0, 400), edge.Position(new(800, 600), new(300, 200)));
        Assert.Equal(new Point(0, 0), edge.MoveTo(new(30, 30), new(100, 100), new(100, 150))
            .Position(new(800, 600), new(300, 200)));
    }

    [Fact]
    public void WidgetAnchorsUseSignedCenterOffsetsAndClampToDisplay()
    {
        Assert.Equal(9, Widget.Anchors.Length);
        foreach (var anchor in Widget.Anchors)
        {
            var widget = new Widget(true, anchor, -15, -20).Normalize("TopLeft");
            Assert.Equal(anchor.EndsWith("Center") ? -15 : 0, widget.MarginX);
            Assert.Equal(anchor.StartsWith("Center") ? -20 : 0, widget.MarginY);
            var position = widget.Position(new(800, 600), new(200, 150));
            Assert.InRange(position.X, 0, 600);
            Assert.InRange(position.Y, 0, 450);
        }
        Assert.Equal(new Point(0, 0), new Widget(true, "BottomRight", 1000, 1000).Position(new(50, 50), new(60, 60)));
        Assert.Equal(new Point(100, 150), new Widget(true, "Center", -50, 0).Position(new(400, 400), new(100, 100)));
    }
}
