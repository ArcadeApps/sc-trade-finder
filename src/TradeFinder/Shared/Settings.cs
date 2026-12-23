using System.Text.Json.Serialization;

namespace TradeFinder.Shared;

public sealed class Settings
{
    internal const string DefaultSourceId = "uex";
    public string SourceId { get; set; } = DefaultSourceId;
    public string[] AdditionalSources { get; set; } = [];
    [JsonIgnore] public string[] ActiveIds => [SourceId, .. AdditionalSources];
    public Dictionary<string, Dictionary<string, string>> PluginOptions { get; set; } = [];
    [JsonIgnore] public Dictionary<string, Dictionary<string, string>> PluginSecrets { get; set; } = [];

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
    public string GameBasePath { get; set; } = "";
    [JsonIgnore] public string SessionPassphrase { get; set; } = "";
    public bool UseLiveBalance { get; set; }

    // Older versions saved a file inside one environment.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TelemetryProfile
    {
        get => null;
        set
        {
            if (string.IsNullOrEmpty(GameBasePath)) GameBasePath = GameInstallation.BasePathFromFile(value, log: false);
        }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GameLogPath
    {
        get => null;
        set
        {
            if (string.IsNullOrEmpty(GameBasePath)) GameBasePath = GameInstallation.BasePathFromFile(value, log: true);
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
    public Dictionary<string, string> ShipModules { get; set; } = [];
    public decimal Cargo { get; set; } = 120;
    public decimal Budget { get; set; } = 1_000_000;
    public decimal MinRoi { get; set; }
    public bool SameSystem { get; set; } = true;
    public OverlaySettings Overlay { get; set; } = new();
    public List<Observation> Observations { get; set; } = [];
    public Dictionary<string, string> Colors { get; set; } = [];
    public Dictionary<string, double> FontScales { get; set; } = new();
    public double Scale(string group) => NormalizeScale(FontScales.GetValueOrDefault(group, 100.5));
    internal static double NormalizeScale(double percent) => Math.Round(Math.Clamp(percent, 80, 200) * 2) / 2;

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
