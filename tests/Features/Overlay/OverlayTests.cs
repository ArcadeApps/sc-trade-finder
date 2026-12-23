using Avalonia;
using Avalonia.Headless.XUnit;
using Lucide.Avalonia;
using TradeFinder.Features.Overlay;
using TradeFinder.Features.RoutePlanning;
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
    public void ApplyingSettingsReusesWidgetsAndRevealsTheirLatestContent()
    {
        var content = new OverlayContent(new OverlaySettings());
        var cargo = content.Widgets["cargo"];
        Assert.False(cargo.IsVisible);
        var planner = new Planner(new Settings { Cargo = 40, Budget = 500, UseLiveBalance = true });
        content.Update(OverlaySummary.From(planner, "Demo"));
        Assert.Equal("Capacity: 40 SCU\nBudget: 500 aUEC", cargo.Text);
        planner.Detect(new(Name: "Area18", Balance: 700));
        content.Update(OverlaySummary.From(planner, "Demo"));

        var settings = new OverlaySettings { Opacity = 65 };
        settings.Widgets["route"] = new(false, "TopLeft");
        settings.Widgets["cargo"] = new(true, "TopRight", TextScale: 150);
        content.Apply(settings);

        Assert.Same(cargo, content.Widgets["cargo"]);
        Assert.Contains(cargo, content.Visible);
        Assert.DoesNotContain(content.Widgets["route"], content.Visible);
        Assert.All(content.Visible, widget => Assert.Equal(0.65, widget.Opacity));
        Assert.Equal(21, cargo.Body.FontSize);
        Assert.Equal("Capacity: 40 SCU\nBalance: 700 aUEC", cargo.Text);
        Assert.Equal("Area18", content.Widgets["location"].Text);
    }

    [AvaloniaFact]
    public void ContentReflectsTheSelectedRouteAndMarketSource()
    {
        var content = new OverlayContent(new OverlaySettings());
        var planner = new Planner(new Settings { FilterMode = "advanced", Origin = 1 });
        content.Update(OverlaySummary.From(planner, "Demo"));
        Assert.Equal("Select a trade terminal to find a route.", content.Widgets["route"].Text);
        Assert.Equal("Waiting for Demo prices", content.Widgets["market"].Text);

        planner.SetMarket(SampleMarket.Create());
        content.Update(OverlaySummary.From(planner, "Demo"));
        Assert.Contains("Gold", content.Widgets["route"].Text);
        Assert.Contains("TDD → Admin", content.Widgets["route"].Text);
        Assert.StartsWith("Demo synced", content.Widgets["market"].Text);
    }

    [AvaloniaFact]
    public void OffscreenWidgetUsesApplicationBrushesWithoutAWindow()
    {
        var widget = new OverlayWidget("route", "Selected trade route", new(true, "TopLeft"));
        OffscreenLayout.Arrange(widget, 1);

        var resources = Application.Current!.Resources;
        Assert.Equal("SELECTED TRADE ROUTE", widget.Title.Text);
        Assert.Same(resources["OverlayTitle"], widget.Title.Foreground);
        Assert.Equal(LucideIconKind.Route, widget.TitleIcon.Kind);
        Assert.Same(widget.Title.Foreground, widget.TitleIcon.Foreground);
        Assert.Same(resources["OverlayText"], widget.Body.Foreground);
        Assert.Same(resources["OverlayBackground"], widget.Background);
        Assert.Same(resources["OverlayBorder"], widget.BorderBrush);
    }

    [AvaloniaFact]
    public void OffscreenIconResizesWithTheWidgetTitle()
    {
        var settings = new Widget(true, "TopLeft");
        var widget = new OverlayWidget("cargo", "Cargo & budget", settings);
        OffscreenLayout.Arrange(widget, 1);
        var initialWidth = widget.TitleIcon.Bounds.Width;
        Assert.True(initialWidth > 0);

        widget.ApplySizes(settings with { TitleScale = 150 });
        OffscreenLayout.Arrange(widget, 1);
        Assert.Equal(initialWidth * 1.5, widget.TitleIcon.Bounds.Width);
    }

    [AvaloniaFact]
    public void OffscreenWidgetResizesWhenRouteTextChanges()
    {
        var widget = new OverlayWidget("route", "Selected trade route", new(true, "TopLeft")) { Text = "Waiting" };
        var initial = OffscreenLayout.Arrange(widget, 1.5);
        Assert.Equal(462, initial.Width);
        widget.Text = "Gold · 20 SCU\nDemo Mine → Demo Port\n1,200 aUEC";
        var trade = OffscreenLayout.Arrange(widget, 1.5);
        Assert.True(trade.Height > initial.Height);
        widget.Text = "Waiting";
        Assert.Equal(initial, OffscreenLayout.Arrange(widget, 1.5));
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
