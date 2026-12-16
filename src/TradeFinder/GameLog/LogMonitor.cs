using System.Runtime.InteropServices;
using System.Text;

namespace TradeFinder;

internal sealed class LogMonitor(string path)
{
    private LocationParser parser = new();
    private long offset;
    private ulong inode;
    private byte[] prefix = [];
    private readonly MemoryStream pending = new();

    public static bool Running(string root = "/proc")
    {
        static bool Game(string value) =>
            Path.GetFileName(value.Replace('\\', '/')).Equals("StarCitizen.exe", StringComparison.OrdinalIgnoreCase);
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            if (!int.TryParse(Path.GetFileName(directory), out _)) continue;
            try
            {
                if (Game(File.ReadAllText(Path.Combine(directory, "comm")).Trim())) return true;
                // The launcher can mention StarCitizen.exe in later arguments.
                var args = File.ReadAllText(Path.Combine(directory, "cmdline"));
                if (Game(args.Split('\0', 2)[0])) return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return false;
    }

    private void Reset()
    {
        parser = new();
        offset = 0;
        pending.SetLength(0);
        prefix = [];
    }

    // statx has the same layout on Linux architectures. Only the inode field is needed.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Stat { [FieldOffset(32)] public ulong Inode; }
    [DllImport("libc", EntryPoint = "statx")]
    private static extern int Statx(int fd, string file, int flags, uint mask, out Stat stat);

    public Location Poll(bool? running = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return new(Status: "Choose Game.log in Settings");
        try
        {
            if (!(running ?? Running()))
            {
                Reset();
                return new(Session: "Offline", Status: "Waiting for Star Citizen");
            }
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var length = file.Length;
            var start = new byte[Math.Min(128, length)];
            file.ReadExactly(start);
            ulong current = OperatingSystem.IsLinux() &&
                Statx(file.SafeFileHandle.DangerousGetHandle().ToInt32(), "", 0x1000, 0x100, out var stat) == 0 ? stat.Inode : 0;
            if (current != inode || length < offset || !start.AsSpan().StartsWith(prefix)) Reset();
            inode = current;
            prefix = start;
            if (offset >= length) return parser.State;
            file.Position = offset;
            byte[] buffer = new byte[65536];
            while (offset < length)
            {
                int count = file.Read(buffer, 0, (int)Math.Min(buffer.Length, length - offset));
                if (count == 0) break;
                offset += count;
                int first = 0;
                for (int i = 0; i < count; i++)
                {
                    if (buffer[i] != '\n') continue;
                    pending.Write(buffer, first, i - first);
                    parser.Read(Encoding.UTF8.GetString(pending.GetBuffer(), 0, (int)pending.Length));
                    pending.SetLength(0);
                    first = i + 1;
                }
                if (pending.Length > 1024 * 1024) pending.SetLength(0);
                pending.Write(buffer, first, count - first);
            }
            return parser.State;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            Reset();
            return new(Status: "Waiting for Game.log to appear");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return parser.State with { Status = ex.Message };
        }
    }
}
