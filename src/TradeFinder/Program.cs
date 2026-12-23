using Avalonia;
using TradeFinder.Shared;
using TradeFinder.Shell;

namespace TradeFinder;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        BuildAvaloniaAppInternal(args).StartWithClassicDesktopLifetime(args);
    }
    
    //Needed for the previewer to work
    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaAppInternal();
    
    private static AppBuilder BuildAvaloniaAppInternal(params string[] args)
    {
        var storage = Storage.Default;
        var state = storage.Load();
        var builder = AppBuilder.Configure(() => new App
        {
            CreateWindow = () => new MainWindow(storage, state)
        });
#if DEBUG
        builder.WithDeveloperTools();
#endif
        if (OperatingSystem.IsLinux())
        {
            builder.UseX11().UseSkia().UseHarfBuzz();
            if (state.Settings.ExperimentalWayland && !args.Contains("--x11"))
                builder.UseWaylandWithFallback();
        }
        else builder.UsePlatformDetect();
        return builder.WithInterFont().LogToTrace();
    }
}
