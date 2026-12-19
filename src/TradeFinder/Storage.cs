using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using LevelDB.Platform;

namespace TradeFinder;

public sealed class Settings
{
    public bool ExperimentalWayland { get; set; }
    public string TelemetryProfile { get; set; } = "";
    [JsonIgnore] public string SessionPassphrase { get; set; } = "";
    public bool UseLiveBalance { get; set; }

    // Migrate old installations without keeping a log path or copying a secret.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GameLogPath
    {
        get => null;
        set
        {
            if (string.IsNullOrEmpty(value) || !Path.IsPathFullyQualified(value)) return;
            var root = Path.GetDirectoryName(value);
            if (root == null) return;
            var user = Directory.Exists(Path.Combine(root, "USER")) ? "USER" : "user";
            TelemetryProfile = Path.Combine(root, user, "client", "0", "Profiles", "default", "attributes.xml");
        }
    }
    public string FilterMode { get; set; } = "simple";
    public string LocationMode { get; set; } = "manual";
    public int Origin { get; set; }
    public string StarSystem { get; set; } = "";
    public string Orbit { get; set; } = "";
    public decimal Cargo { get; set; } = 120;
    public decimal Budget { get; set; } = 1_000_000;
    public decimal MinRoi { get; set; }
    public bool SameSystem { get; set; } = true;
    public OverlaySettings Overlay { get; set; } = new();
    public List<Observation> Observations { get; set; } = [];
    public Dictionary<string, double> FontScales { get; set; } = new();
    public double Scale(string group) => Math.Round(Math.Clamp(FontScales.GetValueOrDefault(group, 100.5), 80, 200) * 2) / 2;

    public void Apply(IReadOnlyCollection<Observation> batch)
    {
        var keys = batch.Select(o => o.Key).ToHashSet();
        Observations.RemoveAll(o => keys.Contains(o.Key));
        Observations.AddRange(batch);
    }
}

internal sealed class Storage(string directory)
{
    public static Storage Default => new(Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "sc-trade-finder"));

    private string Preferences => Path.Combine(directory, "companion.json");
    private string Cache => Path.Combine(directory, "market.json");

    public (Settings Settings, Market? Market, string? Warning) Load()
    {
        Settings settings = new();
        Market? market = null;
        string? warning = null;
        try
        {
            if (File.Exists(Preferences))
                settings = JsonSerializer.Deserialize(File.ReadAllText(Preferences), AppJson.Default.Settings) ?? new();
            else
            {
                var old = Path.Combine(directory, "settings.json");
                if (File.Exists(old))
                    settings = JsonSerializer.Deserialize(File.ReadAllText(old), AppJson.Default.Settings) ?? new();
                var level = Path.Combine(directory, "Local Storage", "leveldb");
                if (Directory.Exists(level))
                {
                    (settings, market) = Import(level, settings);
                    Save(settings);
                    if (market != null) SaveMarket(market);
                }
            }
            if (market == null && File.Exists(Cache))
                market = JsonSerializer.Deserialize(File.ReadAllText(Cache), MarketJson.Default.Market);
        }
        catch (Exception ex)
        {
            warning = $"Could not load all local data. {ex.Message}";
        }
        settings.TelemetryProfile ??= "";
        settings.Overlay = (settings.Overlay ?? new()).Normalize();
        settings.Observations ??= [];
        settings.FontScales ??= new();
        return (settings, market is { Terminals.Length: > 0, Prices.Length: > 0 } ? market : null, warning);
    }

    // Opening a LevelDB database may rewrite its journal. Only open a private snapshot.
    private static (Settings, Market?) Import(string path, Settings initial)
    {
        var snapshot = Directory.CreateTempSubdirectory("sc-trade-");
        try
        {
            foreach (var file in Directory.EnumerateFiles(path))
                File.Copy(file, Path.Combine(snapshot.FullName, Path.GetFileName(file)));
            var status = DB.Open(new(), snapshot.FullName, out var db);
            if (!status.IsOk || db == null) throw new IOException(status.ToString());
            using (db)
            {
                string? Read(string key)
                {
                    var result = db.Get(new(), Encoding.UTF8.GetBytes("_file://\0\u0001" + key), out var value);
                    if (result.IsNotFound) return null;
                    if (!result.IsOk || value.IsEmpty) throw new IOException($"Could not import {key}.");
                    var bytes = value.Span;
                    return (bytes[0] == 1 ? Encoding.Latin1 : Encoding.Unicode).GetString(bytes[1..]);
                }

                var node = JsonSerializer.SerializeToNode(initial, AppJson.Default.Settings)!.AsObject();
                foreach (var key in new[] { "cargo", "budget", "minRoi", "origin", "starSystem", "orbit",
                    "filterMode", "locationMode", "observations", "fontScales" })
                    if (Read(key) is { } data) node[key] = JsonNode.Parse(data);
                var settings = node.Deserialize(AppJson.Default.Settings)!;
                if (settings.FontScales.Count == 0 && Read("fontScale") is { } legacy)
                    foreach (var name in new[] { "body", "headings", "supporting", "profit" })
                        settings.FontScales[name] = JsonSerializer.Deserialize(legacy, AppJson.Default.Double);
                return (settings, Read("market") is { } cache ? JsonSerializer.Deserialize(cache, MarketJson.Default.Market) : null);
            }
        }
        finally { snapshot.Delete(true); }
    }

    public void Save(Settings settings) => Write(Preferences, JsonSerializer.Serialize(settings, AppJson.Default.Settings));
    public void SaveMarket(Market market) => Write(Cache, JsonSerializer.Serialize(market, MarketJson.Default.Market));

    private void Write(string path, string data)
    {
        Directory.CreateDirectory(directory);
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var writer = new StreamWriter(temp, options)) writer.Write(data);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
