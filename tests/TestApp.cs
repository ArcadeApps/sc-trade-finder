using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Microsoft.Extensions.DependencyInjection;
using ReactiveUI.Avalonia;
using TradeFinder.Shared;
using TradeFinder.Shell;

[assembly: AvaloniaTestApplication(typeof(TradeFinder.Tests.TestApp))]

namespace TradeFinder.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new()).UseReactiveUI(_ => { });

    internal static MainWindow CreateWindow(Storage storage, (Settings Settings, Market? Market, string? Warning)? initial = null)
    {
        var host = Program.CreateHost(storage, initial);
        var window = host.Services.GetRequiredService<MainWindow>();
        window.Closed += (_, _) => host.Dispose();
        return window;
    }
}
