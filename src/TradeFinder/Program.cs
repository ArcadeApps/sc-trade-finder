using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ReactiveUI.Avalonia;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Features.Overlay;
using TradeFinder.Features.Preferences;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;
using TradeFinder.Shell;

namespace TradeFinder;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var host = CreateHost(Storage.Default);
        host.Start();
        try
        {
            var services = host.Services;
            Configure(AppBuilder.Configure(services.GetRequiredService<App>),
                services.GetRequiredService<Settings>().ExperimentalWayland && !args.Contains("--x11"))
                .StartWithClassicDesktopLifetime(args);
        }
        finally { host.StopAsync().GetAwaiter().GetResult(); }
    }

    internal static IHost CreateHost(Storage storage, (Settings Settings, Market? Market, string? Warning)? initial = null)
    {
        var (settings, cache, warning) = initial ?? storage.Load();
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Services
            .AddSingleton(storage)
            .AddSingleton(settings)
            .AddSingleton<Planner>()
            .AddSingleton<TelemetrySession>()
            .AddSingleton<PluginCatalog>()
            .AddSingleton(sp => new MarketSession(storage, settings, cache, sp.GetRequiredService<PluginCatalog>()))
            .AddSingleton<RoutePanelViewModel>()
            .AddSingleton(sp => new MainWindowViewModel(storage, sp.GetRequiredService<MarketSession>(),
                sp.GetRequiredService<TelemetrySession>(), sp.GetRequiredService<RoutePanelViewModel>(), warning))
            .AddSingleton(sp => new OverlayWindow(settings.Overlay, sp.GetRequiredService<MainWindowViewModel>().Notify))
            .AddTransient(sp => new SettingsViewModel(settings, storage, sp.GetRequiredService<PluginCatalog>())
            {
                Apply = sp.GetRequiredService<MainWindowViewModel>().ApplySettings
            })
            .AddSingleton(sp => new MainWindow(sp.GetRequiredService<MainWindowViewModel>(),
                sp.GetRequiredService<OverlayWindow>(), sp.GetRequiredService<SettingsViewModel>))
            .AddSingleton(sp => new App(sp.GetRequiredService<MainWindow>,
                sp.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping));
        return builder.Build();
    }

    // The previewer should not load user data or start background work.
    public static AppBuilder BuildAvaloniaApp() => Configure(AppBuilder.Configure<App>(), false);

    private static AppBuilder Configure(AppBuilder builder, bool wayland)
    {
#if DEBUG
        builder.WithDeveloperTools();
#endif
        if (OperatingSystem.IsLinux())
        {
            builder.UseX11().UseSkia().UseHarfBuzz();
            if (wayland) builder.UseWaylandWithFallback();
        }
        else builder.UsePlatformDetect();
        return builder.WithInterFont().UseReactiveUI(_ => { }).LogToTrace();
    }
}
