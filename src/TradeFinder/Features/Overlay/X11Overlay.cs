using System.Runtime.InteropServices;
using Avalonia.Threading;
using Avalonia;

namespace TradeFinder.Features.Overlay;

// One independent X connection owns the shortcut grabs. Closing it releases all grabs.
// Only the two registered shortcuts are delivered to this connection.
internal sealed class X11Overlay : IDisposable
{
    private readonly nint display;
    private readonly nint connection;
    private uint window;
    private readonly Dictionary<byte, Action> shortcuts = [];
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(50) };

    public X11Overlay(Action toggle, Action toggleInput)
    {
        display = XOpenDisplay(0);
        if (display == 0) throw new InvalidOperationException("Could not open the X11 display.");
        connection = XGetXCBConnection(display);
        var compositor = XInternAtom(display, $"_NET_WM_CM_S{XDefaultScreen(display)}", 0);
        NeedsClipping = XGetSelectionOwner(display, compositor) == 0;
        XSetEventQueueOwner(display, 1);
        Register(0x20, toggle);
        Register(0x78, toggleInput);
        timer.Tick += ReadKeys;
        timer.Start();
    }

    public void Attach(nint handle)
    {
        window = (uint)handle;
        // Override-redirect keeps the non-activating overlay outside the WM's fullscreen stack.
        xcb_change_window_attributes(connection, window, 1 << 9, [1]);
        previous = null;
        if (NeedsClipping) Clip([]);
    }

    private void Register(uint symbol, Action action)
    {
        var key = XKeysymToKeycode(display, symbol);
        if (key == 0) return;
        shortcuts[key] = action;
        // Shift + Control, with and without Caps Lock and Num Lock.
        foreach (ushort modifiers in new ushort[] { 5, 7, 21, 23 })
        {
            var cookie = xcb_grab_key_checked(connection, 0, (uint)XDefaultRootWindow(display), modifiers, key, 1, 1);
            var error = xcb_request_check(connection, cookie);
            if (error == 0) continue;
            Marshal.FreeHGlobal(error);
            Console.Error.WriteLine($"Shortcut unavailable for X11 key {key}, modifiers {modifiers}.");
        }
    }

    private void ReadKeys(object? sender, EventArgs args)
    {
        while (xcb_poll_for_event(connection) is var ev && ev != 0)
        {
            var type = Marshal.ReadByte(ev);
            var key = Marshal.ReadByte(ev, 1);
            Marshal.FreeHGlobal(ev);
            if (type == 2 && shortcuts.TryGetValue(key, out var action)) action();
        }
    }

    public bool NeedsClipping { get; }
    private PixelRect[]? previous;
    public void Clip(PixelRect[] bounds)
    {
        if (previous != null && previous.SequenceEqual(bounds)) return;
        previous = bounds;
        // On an X server without a compositor, alpha becomes an opaque fullscreen
        // surface. Limit the window's bounding shape to the actual widget rectangles.
        var rectangles = new short[bounds.Length * 4];
        for (int i = 0; i < bounds.Length; i++)
        {
            rectangles[4 * i] = (short)bounds[i].X;
            rectangles[4 * i + 1] = (short)bounds[i].Y;
            rectangles[4 * i + 2] = (short)bounds[i].Width;
            rectangles[4 * i + 3] = (short)bounds[i].Height;
        }
        XShapeCombineRectangles(display, window, 0, 0, 0, rectangles, bounds.Length, 0, 0);
        XSync(display, 0);
    }

    public void Input(bool clickThrough)
    {
        const int shapeInput = 2;
        if (clickThrough) XShapeCombineRectangles(display, window, shapeInput, 0, 0, [], 0, 0, 0);
        else XShapeCombineMask(display, window, shapeInput, 0, 0, 0, 0);
        XSync(display, 0);
    }

    public void Raise()
    {
        XRaiseWindow(display, window);
        XSync(display, 0);
    }

    public void Dispose()
    {
        timer.Stop();
        XCloseDisplay(display);
    }

    private const string X = "libX11.so.6", Bridge = "libX11-xcb.so.1", Xcb = "libxcb.so.1", Ext = "libXext.so.6";
    [DllImport(X)] private static extern int XDefaultScreen(nint display);
    [DllImport(X)] private static extern nuint XInternAtom(nint display, string name, int onlyIfExists);
    [DllImport(X)] private static extern nuint XGetSelectionOwner(nint display, nuint atom);
    [DllImport(X)] private static extern nint XOpenDisplay(nint name);
    [DllImport(X)] private static extern int XCloseDisplay(nint display);
    [DllImport(X)] private static extern nuint XDefaultRootWindow(nint display);
    [DllImport(X)] private static extern byte XKeysymToKeycode(nint display, nuint symbol);
    [DllImport(X)] private static extern int XRaiseWindow(nint display, nuint window);
    [DllImport(X)] private static extern int XSync(nint display, int discard);
    [DllImport(Bridge)] private static extern nint XGetXCBConnection(nint display);
    [DllImport(Bridge)] private static extern void XSetEventQueueOwner(nint display, int owner);
    [DllImport(Xcb)] private static extern uint xcb_change_window_attributes(nint c, uint id, uint mask, uint[] values);
    [DllImport(Xcb)] private static extern uint xcb_grab_key_checked(nint c, byte owner, uint root, ushort mods, byte key, byte pointerMode, byte keyboardMode);
    [DllImport(Xcb)] private static extern nint xcb_request_check(nint c, uint cookie);
    [DllImport(Xcb)] private static extern nint xcb_poll_for_event(nint c);
    [DllImport(Ext)] private static extern void XShapeCombineRectangles(nint d, nuint window, int kind, int x, int y, short[] rects, int count, int op, int order);
    [DllImport(Ext)] private static extern void XShapeCombineMask(nint d, nuint window, int kind, int x, int y, nuint mask, int op);
}
