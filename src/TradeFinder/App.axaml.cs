using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using TradeFinder.Features.Preferences;
using TradeFinder.Shell;

namespace TradeFinder;

public partial class App : Application
{
    private readonly Func<MainWindow>? createWindow;
    private readonly CancellationToken stopping;

    public App() { }

    internal App(Func<MainWindow> createWindow, CancellationToken stopping)
    {
        this.createWindow = createWindow;
        this.stopping = stopping;
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        AppearanceResources.ApplyColors([]);
    }

    // A session bus can exist without a desktop panel to receive the tray icon.
    private static async Task<bool> HasTray(TrayIcon tray)
    {
        if (tray.NativeMenuExporter == null) return false;
        if (!OperatingSystem.IsLinux()) return true;
        try
        {
            var services = await Tmds.DBus.Protocol.DBusConnection.Session.ListServicesAsync()
                .WaitAsync(TimeSpan.FromSeconds(2));
            return services.Contains("org.kde.StatusNotifierWatcher");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"System tray unavailable. {ex.Message}");
            return false;
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && createWindow != null)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var window = createWindow();
            var show = new NativeMenuItem("Show main window");
            var quit = new NativeMenuItem("Quit SC Trade Finder");
            var toggle = new NativeMenuItem("Toggle overlay");
            var input = new NativeMenuItem("Toggle click-through");
            using var stream = AssetLoader.Open(new Uri("avares://TradeFinder/Assets/icon.png"));
            var tray = new TrayIcon
            {
                Icon = new WindowIcon(stream),
                ToolTipText = "SC Trade Finder",
                Menu = new NativeMenu { Items = { show, toggle, input, new NativeMenuItemSeparator(), quit } },
                IsVisible = true
            };
            TrayIcon.SetIcons(this, [tray]);
            void Show()
            {
                window.Show();
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
            }
            show.Click += (_, _) => Show();
            tray.Clicked += (_, _) => { if (window.IsVisible) window.Hide(); else Show(); };
            toggle.Click += (_, _) => window.Overlay.Toggle();
            input.Click += (_, _) => window.Overlay.ToggleInput();
            bool quitting = false, hasTray = false;
            void Stop()
            {
                if (quitting) return;
                quitting = true;
                window.Stop();
                tray.Dispose();
            }
            void Quit()
            {
                if (quitting) return;
                Stop();
                desktop.Shutdown();
            }
            var registration = stopping.Register(() => Dispatcher.UIThread.Post(Quit));
            desktop.Exit += (_, _) => registration.Dispose();
            quit.Click += (_, _) => Quit();
            desktop.ShutdownRequested += (_, _) => Stop();
            window.Closing += (_, e) =>
            {
                if (quitting || !hasTray) return;
                e.Cancel = true;
                window.Hide();
            };
            window.Closed += (_, _) => Quit();
            Dispatcher.UIThread.Post(async () =>
            {
                if (quitting) return;
                desktop.MainWindow = window;
                window.Start();
                input.IsEnabled = !window.Overlay.NativeWayland;
                hasTray = await HasTray(tray);
                bool showOnLaunch = desktop.Args?.Contains("--show") == true ||
                    (OperatingSystem.IsWindows() && desktop.Args?.Contains("--tray") != true);
                if (!quitting && (showOnLaunch || !hasTray)) Show();
            });
        }
        base.OnFrameworkInitializationCompleted();
    }
}
