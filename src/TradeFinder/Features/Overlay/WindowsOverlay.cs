using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

// One layered popup per widget keeps the rest of the monitor free for the game.
// The main HWND owns the shortcuts even while the planner and widgets are hidden.
internal sealed class WindowsOverlay : IDisposable
{
    private readonly Window main;
    private readonly nint handle;
    private readonly Action<string> notify;
    private readonly Dictionary<int, Action> shortcuts = [];
    private readonly List<(nint Handle, Control Control)> layers = [];
    private readonly SubclassProc mouse;
    private Screen? screen;
    private OverlaySettings? settings;

    public WindowsOverlay(Window main, nint handle, Action toggle, Action toggleInput, Action<string> notify)
    {
        this.main = main;
        this.handle = handle;
        this.notify = notify;
        mouse = (hwnd, message, wParam, lParam, id, data) =>
        {
            const uint WmLeftButtonDoubleClick = 0x203;
            if (message != WmLeftButtonDoubleClick) return DefSubclassProc(hwnd, message, wParam, lParam);
            // Recreate the popups outside their window procedure.
            Dispatcher.UIThread.Post(toggleInput);
            return 0;
        };
        Win32Properties.AddWndProcHookCallback(main, OnMessage);
        Register(0x20, "Space", toggle);
        Register('X', "X", toggleInput);
    }

    private void Register(int key, string name, Action action)
    {
        const uint controlShiftNoRepeat = 0x0002 | 0x0004 | 0x4000;
        if (RegisterHotKey(handle, key, controlShiftNoRepeat, (uint)key)) shortcuts.Add(key, action);
        else notify($"Ctrl+Shift+{name} is unavailable. Use the tray menu instead.");
    }

    private nint OnMessage(nint hwnd, uint message, nint wParam, nint lParam, ref bool handled)
    {
        const uint WmHotkey = 0x0312;
        if (message == WmHotkey && shortcuts.TryGetValue((int)wParam, out var action))
        {
            handled = true;
            action();
        }
        return 0;
    }

    public void Show(Screen target, IEnumerable<Control> controls, OverlaySettings layout, bool clickThrough)
    {
        Hide();
        screen = target;
        settings = layout;
        const uint layered = 0x80000, noActivate = 0x08000000, toolWindow = 0x80, topmost = 8, transparent = 0x20;
        const uint popup = 0x80000000, staticNotify = 0x100;
        uint styles = layered | noActivate | toolWindow | topmost | (clickThrough ? transparent : 0);
        foreach (var control in controls)
        {
            var widget = layout.Widgets[(string)control.Tag!];
            if (!widget.Enabled) continue;
            control.IsVisible = true;
            control.Opacity = layout.Opacity / 100;
            var hwnd = CreateWindowEx(styles, "STATIC", "", popup | staticNotify,
                target.Bounds.X, target.Bounds.Y, 0, 0, 0, 0, 0, 0);
            if (hwnd != 0) layers.Add((hwnd, control));
            if (hwnd == 0 || (!clickThrough && !SetWindowSubclass(hwnd, mouse, 1, 0)))
            {
                Fail(new Win32Exception());
                return;
            }
        }
        Update();
        const int showNoActivate = 4;
        foreach (var layer in layers) ShowWindow(layer.Handle, showNoActivate);
    }

    public void Update()
    {
        if (screen == null || settings == null) return;
        try
        {
            var scale = screen.Scaling;
            var bounds = screen.Bounds;
            var placed = OverlayWindow.LayoutWidgets(layers.Select(l => l.Control), scale, bounds.Size.ToSize(scale), settings);
            foreach (var (hwnd, control) in layers)
            {
                var (size, point) = placed[control];
                var position = new PixelPoint(bounds.X + (int)Math.Round(point.X * scale),
                    bounds.Y + (int)Math.Round(point.Y * scale));
                using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
                bitmap.Render(control);
                Draw(hwnd, position, bitmap);
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private static void Draw(nint hwnd, PixelPoint position, RenderTargetBitmap bitmap)
    {
        var size = bitmap.PixelSize;
        // A negative height selects top-down rows, matching Skia's premultiplied BGRA pixels.
        var header = new BitmapInfoHeader { Size = 40, Width = size.Width, Height = -size.Height, Planes = 1, Bits = 32 };
        var dc = CreateCompatibleDC(0);
        if (dc == 0) throw new Win32Exception();
        nint dib = 0, previous = 0;
        try
        {
            dib = CreateDIBSection(dc, ref header, 0, out var pixels, 0, 0);
            if (dib == 0) throw new Win32Exception();
            previous = SelectObject(dc, dib);
            if (previous == 0) throw new Win32Exception();
            int stride = checked(size.Width * 4);
            bitmap.CopyPixels(new PixelRect(size), pixels, checked(stride * size.Height), stride);
            PixelPoint origin = default;
            const uint useAlpha = 2;
            uint blend = 0x01FF0000; // AC_SRC_OVER, constant alpha 255, AC_SRC_ALPHA
            if (!UpdateLayeredWindow(hwnd, 0, ref position, ref size, dc, ref origin, 0, ref blend, useAlpha))
                throw new Win32Exception();
        }
        finally
        {
            if (previous != 0) SelectObject(dc, previous);
            if (dib != 0) DeleteObject(dib);
            DeleteDC(dc);
        }
    }

    private void Fail(Exception error)
    {
        Hide();
        notify($"Windows overlay unavailable. {error.Message}");
    }

    public void Hide()
    {
        foreach (var layer in layers) DestroyWindow(layer.Handle);
        layers.Clear();
        screen = null;
        settings = null;
    }

    public void Dispose()
    {
        Hide();
        foreach (var key in shortcuts.Keys) UnregisterHotKey(handle, key);
        Win32Properties.RemoveWndProcHookCallback(main, OnMessage);
    }

    [StructLayout(LayoutKind.Sequential, Size = 40)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, Bits;
    }

    private delegate nint SubclassProc(nint hwnd, uint message, nint wParam, nint lParam, nuint id, nuint data);
    [DllImport("comctl32", SetLastError = true)] private static extern bool SetWindowSubclass(nint hwnd, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32")] private static extern nint DefSubclassProc(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("user32")] private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32")] private static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowEx(uint exStyle, string className, string title, uint style, int x, int y,
        int width, int height, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32")] private static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(nint hwnd, nint dest, ref PixelPoint position, ref PixelSize size,
        nint source, ref PixelPoint origin, uint colorKey, ref uint blend, uint flags);
    [DllImport("gdi32", SetLastError = true)] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32", SetLastError = true)] private static extern nint CreateDIBSection(nint dc, ref BitmapInfoHeader header,
        uint usage, out nint pixels, nint section, uint offset);
    [DllImport("gdi32", SetLastError = true)] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32")] private static extern bool DeleteDC(nint dc);
}
