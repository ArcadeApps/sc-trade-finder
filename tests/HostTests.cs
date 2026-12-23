using Avalonia.Headless.XUnit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Features.Preferences;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;
using TradeFinder.Shell;
using Xunit;

namespace TradeFinder.Tests;

public class HostTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("sc-host-");
    public void Dispose() => temp.Delete(true);

    [AvaloniaFact]
    public async Task HostSharesTheLoadedPlannerAndCreatesIndependentSettingsDrafts()
    {
        var storage = new Storage(temp.FullName);
        storage.Save(new Settings { FilterMode = "advanced", Origin = 1 });
        storage.SaveMarket(SampleMarket.Create());
        using var host = Program.CreateHost(storage);
        var token = TestContext.Current.CancellationToken;
        await host.StartAsync(token);
        var services = host.Services;
        var shell = services.GetRequiredService<MainWindowViewModel>();
        var plan = services.GetRequiredService<RoutePanelViewModel>();
        Assert.Same(plan, shell.Plan);
        Assert.Same(services.GetRequiredService<Planner>(), plan.Planner);
        Assert.Same(services.GetRequiredService<Settings>(), shell.Settings);
        Assert.Equal(1000, plan.SelectedRoute?.Profit);
        plan.Cargo = 3;
        Assert.Equal(150, plan.SelectedRoute?.Profit);
        Assert.Equal(3, storage.Load().Settings.Cargo);

        var first = services.GetRequiredService<SettingsViewModel>();
        first.GameBasePath = "relative";
        first.Overlay.Enabled = false;
        first.Providers[0].Enabled = false;
        Assert.Contains("provider", first.Validate());
        first.Providers[0].Enabled = true;
        Assert.Contains("absolute path", first.Validate());
        var second = services.GetRequiredService<SettingsViewModel>();
        Assert.NotSame(first, second);
        Assert.True(second.Overlay.Enabled);
        Assert.Empty(second.GameBasePath!);
        Assert.Null(second.Validate());
        Assert.False(services.GetRequiredService<TelemetrySession>().Started);
        Assert.False(services.GetRequiredService<MarketSession>().IsRefreshing);
        await host.StopAsync(token);
    }
}
