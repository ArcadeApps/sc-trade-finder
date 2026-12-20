using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LevelDB.Platform;

namespace TradeFinder.Shared;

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
        return Path.Combine(directory, id == Settings.DefaultSourceId ? "market.json" : $"market-{id}.json");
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
        settings.SourceId ??= Settings.DefaultSourceId;
        settings.AdditionalSources = (settings.AdditionalSources ?? []).Where(id => !string.IsNullOrEmpty(id) &&
            id != settings.SourceId).Distinct().ToArray();
        settings.PluginOptions ??= [];
        settings.OtherSources ??= [];
        settings.TelemetryProfile ??= "";
        settings.ShipModules ??= [];
        settings.Overlay = (settings.Overlay ?? new()).Normalize();
        settings.Observations ??= [];
        settings.Colors ??= [];
        // Older palettes used the route highlight for overlay titles.
        if (settings.Colors.TryGetValue("HighlightColor", out var highlight))
            settings.Colors.TryAdd("OverlayTitleColor", highlight);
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
    public void SaveMarket(Market market, string id = Settings.DefaultSourceId) => Write(Cache(id), JsonSerializer.Serialize(market, MarketJson.Default.Market));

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
