using System.Windows.Input;
using ReactiveUI;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.MarketSync;
using TradeFinder.Shared;

namespace TradeFinder.Features.Preferences;

internal sealed class SettingsViewModel : ReactiveObject
{
    private readonly Dictionary<string, Dictionary<string, string>> options, secrets;
    internal HashSet<string> EnabledIds { get; }
    private readonly PluginCatalog plugins;
    private string savedGameBasePath;
    internal OverlayPlacement Placement { get; }
    internal OverlaySettings Overlay { get; }
    public AppearanceViewModel Appearance { get; }
    internal bool ConfigurationChanged { get; private set; }
    internal Func<SettingsViewModel, string?>? Apply { get; init; }
    internal event Action? Saved;
    public ICommand Save { get; }
    public ICommand ScanPlugins { get; }
    public PluginViewModel[] Providers { get; private set; } = [];
    public string PluginErrors => string.Join("\n", plugins.Errors);
    public string PluginPath { get; }
    public string? Error { get => field; private set => this.RaiseAndSetIfChanged(ref field, value); }
    public string? GameBasePath { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public string? Passphrase { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public bool UseLiveBalance { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public bool ExperimentalWayland { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public decimal? Opacity { get => field; set => this.RaiseAndSetIfChanged(ref field, value); }
    public decimal Cargo { get; }
    public decimal Budget { get; }

    public SettingsViewModel(Settings settings, Storage storage, PluginCatalog? catalog = null)
    {
        plugins = catalog ?? new(storage);
        PluginPath = storage.Plugins;
        EnabledIds = settings.ActiveIds.ToHashSet();
        options = CopyConfiguration(settings.PluginOptions);
        secrets = CopyConfiguration(settings.PluginSecrets);
        ExperimentalWayland = settings.ExperimentalWayland;
        GameBasePath = savedGameBasePath = settings.GameBasePath;
        Passphrase = settings.SessionPassphrase;
        UseLiveBalance = settings.UseLiveBalance;
        Overlay = settings.Overlay.Normalize();
        Placement = new(Overlay);
        Opacity = (decimal)Overlay.Opacity;
        Cargo = settings.Cargo;
        Budget = settings.Budget;
        Appearance = new(settings);
        Save = ReactiveCommand.Create(SaveChanges);
        ScanPlugins = ReactiveCommand.Create(Scan);
        Scan();
    }

    private void Scan()
    {
        plugins.Scan();
        var missing = EnabledIds.Except(plugins.Sources.Select(p => p.Id));
        Providers = [
            .. plugins.Sources.Select(source => new PluginViewModel(this, source.Id, source)),
            .. missing.Select(id => new PluginViewModel(this, id, null))
        ];
        this.RaisePropertyChanged(nameof(Providers));
        this.RaisePropertyChanged(nameof(PluginErrors));
    }

    private void SaveChanges()
    {
        if (Appearance.Downloading) return;
        Error = Validate();
        if (Error != null || Apply == null) return;
        Error = Apply(this);
        ConfigurationChanged = false;
        if (Error != null) return;
        Appearance.Status = null;
        Saved?.Invoke();
    }

    internal string? Validate()
    {
        if (EnabledIds.Count == 0) return "Enable at least one market provider in Plugins.";
        string path = GameBasePath?.Trim() ?? "";
        // An offline game drive shouldn't block unrelated preferences or a manual passphrase.
        if (path.Length > 0 && path != savedGameBasePath)
        {
            if (!Path.IsPathFullyQualified(path) || !Directory.Exists(path))
                return "Enter an absolute path to the StarCitizen folder or leave it empty.";
            if (GameInstallation.ProfileIn(path) != null)
                return "Select the StarCitizen folder one level above the game environment.";
        }
        if (Passphrase is { Length: > 0 } key && !TelemetryMonitor.Valid(key))
            return "Use up to 128 printable ASCII characters for the passphrase.";
        return null;
    }

    internal Dictionary<string, string> Configuration(string id, bool secret) =>
        (secret ? secrets : options).GetValueOrDefault(id) ?? [];

    internal void SaveConfiguration(string id, PluginField field, string? value)
    {
        var target = field.Secret ? secrets : options;
        if (!target.TryGetValue(id, out var values)) target[id] = values = [];
        if (string.IsNullOrEmpty(value)) values.Remove(field.Key);
        else values[field.Key] = value;
        (field.Secret ? options : secrets).GetValueOrDefault(id)?.Remove(field.Key);
        ConfigurationChanged = true;
    }

    private static Dictionary<string, Dictionary<string, string>> CopyConfiguration(
        Dictionary<string, Dictionary<string, string>> values) =>
        values.ToDictionary(p => p.Key, p => new Dictionary<string, string>(p.Value));

    internal void ApplyTo(Settings settings)
    {
        settings.EnableSources(EnabledIds.ToArray());
        settings.PluginOptions = CopyConfiguration(options);
        settings.PluginSecrets = CopyConfiguration(secrets);
        settings.ExperimentalWayland = ExperimentalWayland;
        settings.GameBasePath = savedGameBasePath = GameBasePath?.Trim() ?? "";
        settings.SessionPassphrase = Passphrase ?? "";
        settings.UseLiveBalance = UseLiveBalance;
        Overlay.Opacity = (double)(Opacity ?? 90);
        settings.Overlay = Overlay.Normalize();
        Appearance.ApplyTo(settings);
    }
}

internal sealed class PluginViewModel(SettingsViewModel draft, string id, MarketSource? source) : ReactiveObject
{
    public string Id => id;
    public MarketSource? Source => source;
    public string Name => source?.Name ?? $"{id} (missing)";
    public bool CanConfigure => source is { Fields.Length: > 0 };
    public bool Enabled
    {
        get => draft.EnabledIds.Contains(id);
        set
        {
            if (value) draft.EnabledIds.Add(id);
            else draft.EnabledIds.Remove(id);
            this.RaisePropertyChanged();
        }
    }

    public string Detail => source switch
    {
        null => "Using cached data only. Reinstall this provider or disable it.",
        { Fields.Length: 0 } => "No configuration needed",
        _ => string.Join("  ·  ", source.Fields.Select(f =>
            $"{f.Label} {(draft.Configuration(id, f.Secret).ContainsKey(f.Key) ? "set" : "empty")}"))
    };

    public void ConfigurationUpdated() => this.RaisePropertyChanged(nameof(Detail));
}
