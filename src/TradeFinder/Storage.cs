using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using LevelDB.Platform;

namespace TradeFinder;

public sealed class Settings
{
    public string SourceId { get; set; } = MarketSource.DefaultId;
    public string[] AdditionalSources { get; set; } = [];
    [JsonIgnore] public string[] ActiveIds => [SourceId, .. AdditionalSources];
    public Dictionary<string, Dictionary<string, string>> PluginOptions { get; set; } = [];
    [JsonIgnore] public Dictionary<string, Dictionary<string, string>> PluginSecrets { get; set; } = [];

    internal Dictionary<string, string> Configuration(MarketSource source)
    {
        Dictionary<string, string> values = [];
        foreach (var field in source.Fields)
        {
            var options = field.Secret ? PluginSecrets : PluginOptions;
            if (options.GetValueOrDefault(source.Id)?.TryGetValue(field.Key, out var value) == true)
                values[field.Key] = value;
        }
        return values;
    }

    internal void EnableSources(string[] ids)
    {
        SelectSource(ids.Contains(SourceId) ? SourceId : ids.First());
        AdditionalSources = ids.Where(id => id != SourceId).Distinct().ToArray();
    }

    private List<Observation>? FindReports(string id) =>
        id == SourceId ? Observations : OtherSources.GetValueOrDefault(id)?.Observations;

    internal IReadOnlyList<Observation> Reports(string id) => FindReports(id) is { } reports ? reports : [];

    internal void RemoveReport(string id, Observation report) => FindReports(id)?.Remove(report);

    // The primary source keeps the original top-level fields for existing UEX installations.
    public record Selection(int Origin, string StarSystem, string Orbit, int Destination,
        string DestinationSystem, string DestinationOrbit, List<Observation> Observations);
    [JsonPropertyName("inactiveSources")] public Dictionary<string, Selection> OtherSources { get; set; } = [];

    internal void SelectSource(string id)
    {
        if (SourceId == id) return;
        OtherSources[SourceId] = new(Origin, StarSystem, Orbit, Destination,
            DestinationSystem, DestinationOrbit, Observations);
        OtherSources.Remove(id, out var saved);
        SourceId = id;
        Origin = saved?.Origin ?? 0;
        StarSystem = saved?.StarSystem ?? "";
        Orbit = saved?.Orbit ?? "";
        Destination = saved?.Destination ?? 0;
        DestinationSystem = saved?.DestinationSystem ?? "";
        DestinationOrbit = saved?.DestinationOrbit ?? "";
        Observations = saved?.Observations ?? [];
    }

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
    public bool BetweenTerminals { get; set; }
    public bool BothDirections { get; set; }
    public int Destination { get; set; }
    public string DestinationSystem { get; set; } = "";
    public string DestinationOrbit { get; set; } = "";
    public decimal Cargo { get; set; } = 120;
    public decimal Budget { get; set; } = 1_000_000;
    public decimal MinRoi { get; set; }
    public bool SameSystem { get; set; } = true;
    public OverlaySettings Overlay { get; set; } = new();
    public List<Observation> Observations { get; set; } = [];
    public Dictionary<string, double> FontScales { get; set; } = new();
    public double Scale(string group) => Math.Round(Math.Clamp(FontScales.GetValueOrDefault(group, 100.5), 80, 200) * 2) / 2;

    public void Apply(IReadOnlyCollection<Observation> batch, string? source = null)
    {
        if (batch.Count == 0) return;
        var id = source ?? SourceId;
        var reports = FindReports(id);
        if (reports == null)
        {
            reports = [];
            OtherSources[id] = new(0, "", "", 0, "", "", reports);
        }
        var keys = batch.Select(o => o.Key).ToHashSet();
        reports.RemoveAll(o => keys.Contains(o.Key));
        reports.AddRange(batch);
    }
}

internal sealed class Storage(string directory)
{
    public static Storage Default => new(Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "sc-trade-finder"));

    private string Preferences => Path.Combine(directory, "companion.json");
    internal string Plugins => Path.Combine(directory, "plugins");
    private string Cache(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            throw new InvalidDataException("Invalid market source ID.");
        return Path.Combine(directory, id == MarketSource.DefaultId ? "market.json" : $"market-{id}.json");
    }

    internal Market? LoadMarket(string id)
    {
        var path = Cache(id);
        return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), MarketJson.Default.Market)?.Validate() : null;
    }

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
            market ??= LoadMarket(settings.SourceId);
        }
        catch (Exception ex)
        {
            warning = $"Could not load all local data. {ex.Message}";
        }
        settings.SourceId ??= MarketSource.DefaultId;
        settings.AdditionalSources = (settings.AdditionalSources ?? []).Where(id => !string.IsNullOrEmpty(id) &&
            id != settings.SourceId).Distinct().ToArray();
        settings.PluginOptions ??= [];
        settings.OtherSources ??= [];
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
    public void SaveMarket(Market market, string id = MarketSource.DefaultId) => Write(Cache(id), JsonSerializer.Serialize(market, MarketJson.Default.Market));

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
