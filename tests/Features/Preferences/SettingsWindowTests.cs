using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TradeFinder.Features.Preferences;
using TradeFinder.Shared;
using Xunit;

namespace TradeFinder.Tests;

public class SettingsWindowTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-tests-");
    public void Dispose() => temp.Delete(true);

    [AvaloniaFact]
    public void SettingsAreDraftsUntilApplied()
    {
        var s = new Settings();
        var dialog = new SettingsWindow(s);
        dialog.Show();
        dialog.FindControl<NumericUpDown>("OffsetX")!.Value = 80;
        Assert.Equal(24, s.Overlay.Widgets["route"].MarginX);
        dialog.ApplyTo(s);
        Assert.Equal(80, s.Overlay.Widgets["route"].MarginX);
        dialog.Close();
    }

    [AvaloniaFact]
    public void TelemetrySettingsPersistOnlyProfilePathAndBudgetPreference()
    {
        var storage = new Storage(temp.FullName);
        var settings = new Settings();
        var dialog = new SettingsWindow(settings);
        dialog.Show();
        var profile = Path.Combine(temp.FullName, "Star Citizen", "attributes.xml");
        dialog.FindControl<TextBox>("PathField")!.Text = profile;
        dialog.FindControl<TextBox>("Passphrase")!.Text = "session-only";
        dialog.FindControl<CheckBox>("LiveBalance")!.IsChecked = true;
        Assert.Empty(settings.SessionPassphrase);
        dialog.ApplyTo(settings);
        dialog.Close();
        Assert.Equal("session-only", settings.SessionPassphrase);
        storage.Save(settings);
        var json = File.ReadAllText(Path.Combine(temp.FullName, "companion.json"));
        Assert.DoesNotContain("session-only", json);
        Assert.DoesNotContain("gameLogPath", json);
        var saved = storage.Load().Settings;
        Assert.Equal(profile, saved.TelemetryProfile);
        Assert.True(saved.UseLiveBalance);
        Assert.Empty(saved.SessionPassphrase);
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
        dialog.ApplyTo(settings);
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
        native.ApplyTo(saved);
        native.Close();
        Assert.False(saved.ExperimentalWayland);
        Assert.False(saved.Overlay.ClickThrough);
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
