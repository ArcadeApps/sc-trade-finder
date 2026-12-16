using Avalonia;

namespace TradeFinder;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var builder = AppBuilder.Configure<App>();
        if (OperatingSystem.IsLinux()) builder.UseX11().UseSkia().UseHarfBuzz();
        else builder.UsePlatformDetect();
        builder.WithInterFont().LogToTrace().StartWithClassicDesktopLifetime(args);
    }
}
