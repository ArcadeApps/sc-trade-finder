using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using NWayland.Protocols.Wayland;
using NWayland.Protocols.Wlr.WlrLayerShellUnstableV1;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

// Avalonia owns the planner's Wayland connection. Layer surfaces need their own
// role from creation, so render the same widget controls on a separate connection.
internal sealed class WaylandOverlay(Action<string> notify, Screen screen, OverlaySettings layout) : WlRegistry.Listener, IDisposable
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly List<Layer> layers = [];
    private readonly Dictionary<string, WlOutput> outputs = [];
    private WlDisplay? display;
    private WlCompositor? compositor;
    private WlShm? shm;
    private ZwlrLayerShellV1? shell;

    private readonly Size screenSize = screen.Bounds.Size.ToSize(screen.Scaling);

    public void Show(IEnumerable<Control> widgets)
    {
        try
        {
            display = WlDisplay.Connect(null) ?? throw new IOException("Cannot connect to Wayland.");
            display.GetRegistry(this);
            // Discover globals, then collect the connector names from wl_output.
            if (display.Roundtrip() < 0 || display.Roundtrip() < 0)
                throw new IOException("Cannot read Wayland outputs.");
            if (shell == null || compositor == null || shm == null)
                throw new NotSupportedException("This compositor does not support Wayland layer-shell.");

            var output = outputs.GetValueOrDefault(OverlayWindow.ScreenId(screen));

            var scale = (int)Math.Ceiling(screen.Scaling);
            var visible = widgets.Where(c => layout.Widgets[(string)c.Tag!].Enabled).ToArray();
            foreach (var control in visible)
            {
                control.IsVisible = true;
                control.Opacity = layout.Opacity / 100;
            }
            var placed = OverlayWindow.LayoutWidgets(visible, 1, screenSize, layout);
            foreach (var control in visible)
                layers.Add(new Layer(compositor, shell, shm, output, control, placed[control], scale));
            display.Flush();
            timer.Tick += Dispatch;
            timer.Start();
        }
        catch (Exception ex) { Fail(ex); }
    }

    protected override void Global(WlRegistry registry, uint name, string protocol, uint version)
    {
        switch (protocol)
        {
            case "wl_compositor" when version >= 3:
                compositor = WlCompositor.Bind(registry, name, 3);
                break;
            case "wl_shm":
                shm = WlShm.Bind(registry, name, 1);
                break;
            case "zwlr_layer_shell_v1":
                shell = ZwlrLayerShellV1.Bind(registry, name, 1);
                break;
            case "wl_output" when version >= 4:
                WlOutput.Bind(registry, name, 4, new OutputNames(outputs));
                break;
        }
    }

    private sealed class OutputNames(Dictionary<string, WlOutput> outputs) : WlOutput.Listener
    {
        protected override void Name(WlOutput output, string name) => outputs[name] = output;
    }

    // Only the UI thread reads this connection. Never block it awaiting a configure.
    [StructLayout(LayoutKind.Sequential)]
    private struct PollFd { public int Fd; public short Events, Revents; }

    [DllImport("libc")]
    private static extern int poll(ref PollFd fds, nuint count, int timeout);

    private void Dispatch(object? sender, EventArgs args)
    {
        try
        {
            var fd = new PollFd { Fd = display!.GetFd(), Events = 1 };
            if (poll(ref fd, 1, 0) <= 0) return;
            if (display.Dispatch() < 0) throw new IOException("Wayland connection lost.");
            // Render outside the native callbacks so rendering errors can be reported safely.
            foreach (var layer in layers)
                if (layer.NeedsDraw) layer.Draw();
            display.Flush();
        }
        catch (Exception ex) { Fail(ex); }
    }

    public void Update()
    {
        try
        {
            var placed = OverlayWindow.LayoutWidgets(layers.Select(l => l.Control), 1, screenSize, layout);
            foreach (var layer in layers) layer.Draw(placed[layer.Control]);
            display?.Flush();
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void Fail(Exception ex)
    {
        Dispose();
        notify($"Wayland overlay unavailable. {ex.Message} Disable native Wayland and restart to use X11.");
    }

    public void Dispose()
    {
        timer.Stop();
        timer.Tick -= Dispatch;
        layers.Clear();
        display?.Dispose();
        display = null;
    }

    private sealed class Layer : ZwlrLayerSurfaceV1.Listener
    {
        private readonly WlShm shm;
        private readonly WlSurface surface;
        private readonly ZwlrLayerSurfaceV1 layer;
        public Control Control { get; }
        private (PixelSize Size, Point Position) placement;
        private readonly int scale;
        private bool configured;
        public bool NeedsDraw { get; private set; }

        public Layer(WlCompositor compositor, ZwlrLayerShellV1 shell, WlShm shm, WlOutput? output,
            Control control, (PixelSize Size, Point Position) placement, int scale)
        {
            this.shm = shm;
            Control = control;
            this.placement = placement;
            this.scale = scale;
            surface = compositor.CreateSurface();
            layer = shell.GetLayerSurface(surface, output, ZwlrLayerShellV1.LayerEnum.Overlay, "sc-trade-finder", this);
            layer.SetAnchor(ZwlrLayerSurfaceV1.AnchorEnum.Top | ZwlrLayerSurfaceV1.AnchorEnum.Left);
            layer.SetExclusiveZone(-1);
            var empty = compositor.CreateRegion();
            surface.SetInputRegion(empty);
            empty.Destroy();
            surface.SetBufferScale(scale);
            Layout();
            surface.Commit();
        }

        protected override void Configure(ZwlrLayerSurfaceV1 sender, uint serial, uint width, uint height)
        {
            sender.AckConfigure(serial);
            if (!configured) NeedsDraw = true;
            configured = true;
        }

        protected override void Closed(ZwlrLayerSurfaceV1 sender)
        {
            configured = NeedsDraw = false;
            sender.Destroy();
            surface.Destroy();
        }

        private PixelSize Layout()
        {
            var (size, point) = placement;
            layer.SetMargin((int)Math.Round(point.Y), 0, 0, (int)Math.Round(point.X));
            layer.SetSize((uint)size.Width, (uint)size.Height);
            return new(size.Width * scale, size.Height * scale);
        }

        public void Draw((PixelSize Size, Point Position)? updated = null)
        {
            if (updated.HasValue) placement = updated.Value;
            if (!configured) return;
            NeedsDraw = false;
            var size = Layout();
            using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
            bitmap.Render(Control);
            int stride = checked(size.Width * 4), length = checked(stride * size.Height);
            // Each commit gets fresh shared storage. The compositor keeps its own
            // reference to the file descriptor until it finishes using the pixels.
            using var file = MemoryMappedFile.CreateNew(null, length);
            using var view = file.CreateViewAccessor();
            bitmap.CopyPixels(new PixelRect(size), view.SafeMemoryMappedViewHandle.DangerousGetHandle(), length, stride);
            var pool = shm.CreatePool((int)file.SafeMemoryMappedFileHandle.DangerousGetHandle(), length);
            var buffer = pool.CreateBuffer(0, size.Width, size.Height, stride, WlShm.FormatEnum.Argb8888);
            pool.Destroy();
            surface.Attach(buffer, 0, 0);
            surface.Damage(0, 0, int.MaxValue, int.MaxValue);
            surface.Commit();
            buffer.Destroy();
        }
    }
}
