using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

namespace TradeFinder;

public partial class MainWindow : ShadUI.Window
{
    private readonly Storage storage;
    private readonly Settings settings;
    private readonly Planner planner;
    private readonly CancellationTokenSource lifetime = new();
    private readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer refreshTimer = new() { Interval = TimeSpan.FromMinutes(30) };
    private TelemetryMonitor? monitor;
    private CancellationTokenSource? connection;
    private readonly PluginCatalog plugins;
    private readonly Dictionary<string, Market> markets = [];
    private MarketSource? Provider(string id) => plugins.Sources.Find(s => s.Id == id);
    private string ProviderName(string id) => Provider(id)?.Name ?? id;
    private string SourceLabel => settings.AdditionalSources.Length == 0 ? ProviderName(settings.SourceId)
        : $"{settings.ActiveIds.Length} providers";
    private CancellationTokenSource? refresh;
    private bool updating, compact;
    private long ageMinute;
    internal OverlayWindow Overlay { get; }

    public MainWindow() : this(Storage.Default) { }

    internal MainWindow(Storage storage) : this(storage, storage.Load()) { }

    internal MainWindow(Storage storage, (Settings Settings, Market? Market, string? Warning) state)
    {
        this.storage = storage;
        (settings, var cache, var warning) = state;
        plugins = new(storage);
        plugins.Scan();
        planner = new(settings);
        if (cache != null) markets[settings.SourceId] = cache;
        ApplyFonts();
        InitializeComponent();
        Overlay = new(settings.Overlay, Notify);
        if (warning != null) Notify(warning);
        LoadMarkets();
        Cargo.Value = settings.Cargo;
        Budget.Value = settings.Budget;
        Roi.Value = settings.MinRoi;
        Automatic.IsChecked = settings.LocationMode == "auto";
        SameSystem.IsChecked = settings.SameSystem;
        BetweenTerminals.IsChecked = settings.BetweenTerminals;
        BothDirections.IsChecked = settings.BothDirections;
        Simple.Click += (_, _) => ChangeSettings(() => settings.FilterMode = "simple");
        Advanced.Click += (_, _) => ChangeSettings(() => settings.FilterMode = "advanced");
        Manual.Click += (_, _) => ChangeSettings(() =>
        {
            settings.FilterMode = "advanced";
            settings.LocationMode = "manual";
            Automatic.IsChecked = false;
        });
        Automatic.IsCheckedChanged += (_, _) => ChangeSettings(() =>
            settings.LocationMode = Automatic.IsChecked == true ? "auto" : "manual");
        SameSystem.IsCheckedChanged += (_, _) => ChangeSettings(() =>
            settings.SameSystem = SameSystem.IsChecked == true);
        BetweenTerminals.IsCheckedChanged += (_, _) => ChangeSettings(() =>
            settings.BetweenTerminals = BetweenTerminals.IsChecked == true);
        BothDirections.IsCheckedChanged += (_, _) => ChangeSettings(() =>
            settings.BothDirections = BothDirections.IsChecked == true);
        ConnectLocation(Systems, Orbits, Terminals, planner.SelectSystem, planner.SelectOrbit, planner.SelectTerminal);
        ConnectLocation(DestinationSystems, DestinationOrbits, DestinationTerminals,
            planner.SelectDestinationSystem, planner.SelectDestinationOrbit, planner.SelectDestination);
        Cargo.ValueChanged += (_, _) => ChangeSettings(() => settings.Cargo = Cargo.Value ?? 0, keepSelection: true);
        Budget.ValueChanged += (_, _) =>
        {
            if (!planner.LiveBudget) ChangeSettings(() => settings.Budget = Budget.Value ?? 0, keepSelection: true);
        };
        Roi.ValueChanged += (_, _) => ChangeSettings(() => settings.MinRoi = Roi.Value ?? 0);

        RouteList.SelectionChanged += (_, _) =>
        {
            if (updating || RouteList.SelectedItem is not Route route) return;
            planner.SelectRoute(route);
            ShowTrade();
        };
        SizeChanged += (_, _) => LayoutSummary();
        Refresh.Click += async (_, _) => await RefreshMarket();
        refreshTimer.Tick += async (_, _) => await RefreshMarket();
        poll.Tick += (_, _) => Poll();
        RenderPlanner();
    }

    private void ConnectLocation(ComboBox systems, ComboBox orbits, ComboBox terminals,
        Action<string> selectSystem, Action<string> selectOrbit, Action<int> selectTerminal)
    {
        systems.SelectionChanged += (_, _) =>
        {
            if (systems.SelectedItem is string system) Change(() => selectSystem(system));
        };
        orbits.SelectionChanged += (_, _) =>
        {
            if (orbits.SelectedItem is Orbit orbit) Change(() => selectOrbit(orbit.Key));
        };
        terminals.SelectionChanged += (_, _) =>
        {
            if (terminals.SelectedItem is Terminal terminal) Change(() => selectTerminal(terminal.Id));
        };
    }

    internal void Start()
    {
        Overlay.Start(this, settings.ExperimentalWayland);
        poll.Start();
        refreshTimer.Start();
        Connect();
        _ = RefreshMarket();
    }

    internal void Stop()
    {
        lifetime.Cancel();
        Disconnect();
        poll.Stop();
        refreshTimer.Stop();
        Overlay.Stop();
    }

    private void ApplyFonts()
    {
        var resources = Application.Current!.Resources;
        resources["BodySize"] = 14 * settings.Scale("body") / 100;
        resources["HeadingSize"] = 20 * settings.Scale("headings") / 100;
        resources["PageSize"] = 28 * settings.Scale("headings") / 100;
        resources["DetailSize"] = 12 * settings.Scale("supporting") / 100;
        resources["ProfitSize"] = 34 * settings.Scale("profit") / 100;
    }

    private void ChangeSettings(Action change, bool keepSelection = false) => Change(() =>
    {
        change();
        planner.Calculate(keepSelection);
    });

    private void Change(Action change)
    {
        if (updating) return;
        updating = true;
        try { change(); }
        finally { updating = false; }
        Save();
        RenderPlanner();
    }

    private void Notify(string message)
    {
        Notice.IsVisible = true;
        Notice.Text = message;
    }

    private void Save()
    {
        try { storage.Save(settings); }
        catch (Exception ex) { Notify($"Changes are active for this session only. {ex.Message}"); }
    }

    private void Disconnect()
    {
        connection?.Cancel();
        connection?.Dispose();
        connection = null;
        monitor = null;
    }

    private async void Connect()
    {
        Disconnect();
        connection = new();
        var token = connection.Token;
        var current = monitor = new TelemetryMonitor(settings.TelemetryProfile, settings.SessionPassphrase);
        Poll();
        try { await Task.Run(() => current.Run(token), token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (monitor != current) return;
            Disconnect();
            planner.Detect(new(Status: $"Telemetry stopped ({ex.GetType().Name}) · Check Settings"));
            RenderPlanner();
        }
    }

    private void Poll()
    {
        if (monitor == null) return;
        var snapshot = monitor.Latest;
        var previous = planner.Telemetry;
        if (snapshot != previous)
        {
            planner.Detect(snapshot);
            if (snapshot.Name != previous.Name || snapshot.SystemName != previous.SystemName ||
                snapshot.Balance != previous.Balance || snapshot.Status != previous.Status)
            {
                RenderPlanner();
                return;
            }
            ShowTelemetry();
            Overlay.Update(planner, SourceLabel);
        }
        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60 != ageMinute) ShowTrade();
    }

    private void ShowTelemetry()
    {
        var state = planner.Telemetry;
        DetectedName.Text = state.Label;
        TelemetryStatus.Text = state.Detail;
        ToolTip.SetTip(TelemetryStatus, string.Join("\n", new[] { state.Hierarchy ?? state.Label,
            state.Id, state.Vehicle, state.Travel }.Where(s => !string.IsNullOrEmpty(s))));
        Indicator.Fill = new SolidColorBrush(Color.Parse(state.Balance == null ? "#BDA6FF" : "#64E2B1"));
    }

    private void LoadMarkets(bool reset = false)
    {
        foreach (var id in settings.ActiveIds)
        {
            if (markets.ContainsKey(id)) continue;
            try
            {
                if (storage.LoadMarket(id) is { } cache) markets[id] = cache;
            }
            catch (Exception ex) { Notify($"Could not load {ProviderName(id)} cache. {ex.Message}"); }
        }
        UpdateMarkets(reset);
    }

    private void UpdateMarkets(bool reset = false) => planner.SetMarkets(settings.ActiveIds
        .Where(markets.ContainsKey).Select(id => new ProviderMarket(id, ProviderName(id), markets[id])), reset);

    internal async Task RefreshMarket(bool restart = false)
    {
        if (refresh != null && !restart) return;
        refresh?.Cancel();
        using var current = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        refresh = current;
        Refresh.IsEnabled = false;
        MarketError.IsVisible = false;
        MarketError.Text = "";
        Sync.Text = "Syncing…";

        async Task RefreshOne(string id)
        {
            try
            {
                var source = Provider(id) ?? throw new InvalidOperationException("Plugin missing. Check Settings → Plugins.");
                var config = settings.Configuration(source);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(current.Token);
                timeout.CancelAfter(TimeSpan.FromMinutes(2));
                var token = timeout.Token;
                var market = await Task.Run(() => source.Download(config, token), token).WaitAsync(token);
                token.ThrowIfCancellationRequested();
                markets[id] = market;
                UpdateMarkets();
                RenderPlanner();
                try { await Task.Run(() => storage.SaveMarket(market, id)); }
                catch (Exception ex) { if (!current.IsCancellationRequested) Notify($"Could not cache {source.Name}. {ex.Message}"); }
            }
            catch (Exception ex)
            {
                if (current.IsCancellationRequested) return;
                var error = ex is OperationCanceledException ? "Request timed out." : ex.Message;
                MarketError.Text += (MarketError.IsVisible ? "\n" : "") + $"{ProviderName(id)} refresh failed. {error}" +
                    (markets.ContainsKey(id) ? " Showing cached data." : "");
                MarketError.IsVisible = true;
            }
        }
        try { await Task.WhenAll(settings.ActiveIds.Select(RefreshOne)); }
        finally
        {
            if (refresh == current)
            {
                refresh = null;
                Refresh.IsEnabled = true;
                if (!lifetime.IsCancellationRequested) RenderPlanner();
            }
        }
    }

    private void RenderPlanner()
    {
        updating = true;
        try
        {
            LayoutSummary();
            var single = settings.AdditionalSources.Length == 0;
            SourceLink.Content = SourceLabel + (single && Provider(settings.SourceId)?.Website != null ? " ↗" : "");
            SourceLink.IsEnabled = !single || Provider(settings.SourceId)?.Website != null;
            ToolTip.SetTip(SourceLink, string.Join("\n", settings.ActiveIds.Select(id =>
                $"{ProviderName(id)} · {(markets.TryGetValue(id, out var data) ? Routes.Age(data.FetchedAt) : "Offline")}")));
            var simple = planner.Simple;
            var auto = planner.Automatic;
            Simple.Classes.Set("Primary", simple);
            Simple.Classes.Set("Ghost", !simple);
            Advanced.Classes.Set("Primary", !simple);
            Advanced.Classes.Set("Ghost", simple);
            LocationRow.IsVisible = Options.IsVisible = RoiField.IsVisible = !simple;
            Detected.IsVisible = simple;
            Grid.SetColumn(CargoField, simple ? 1 : 0);
            Grid.SetColumn(BudgetField, simple ? 2 : 1);
            ShowTelemetry();
            BudgetLabel.Text = planner.LiveBudget ? "LIVE BALANCE  ·  aUEC" : "BUDGET  ·  aUEC";
            Budget.IsEnabled = !planner.LiveBudget;
            if (Budget.Value != planner.Budget) Budget.Value = planner.Budget;
            SameSystem.IsVisible = !planner.BetweenTerminals;
            DestinationRow.IsVisible = BothDirections.IsVisible = planner.BetweenTerminals;
            OriginLabel.Text = planner.BothDirections ? "TERMINAL A" : "BUY TERMINAL";
            DestinationLabel.Text = planner.BothDirections ? "TERMINAL B" : "SELL TERMINAL";
            var detected = planner.Origin ?? planner.Choices.FirstOrDefault();
            RenderLocation(Systems, Orbits, Terminals,
                auto ? detected?.StarSystemName : settings.StarSystem,
                auto ? detected?.GetOrbit().Key : settings.Orbit, planner.Choices, planner.Origin, auto);
            if (planner.BetweenTerminals)
                RenderLocation(DestinationSystems, DestinationOrbits, DestinationTerminals,
                    settings.DestinationSystem, settings.DestinationOrbit, planner.DestinationChoices, planner.Destination);
            Import.IsEnabled = planner.Book.Entries.Length > 0;
            History.Content = $"Price overrides ({settings.ActiveIds.Sum(id => settings.Reports(id).Count)})";
            Count.Text = $"Available routes   {planner.Ranked.Length:N0}";
            Table.IsVisible = planner.Ranked.Length > 0;
            const int routeLimit = 30;
            RouteList.ItemsSource = planner.Ranked.Take(routeLimit).ToArray();
            RouteList.SelectedItem = planner.Active;
            if (planner.Ranked.Length > routeLimit) Count.Text += $"  ·  Top {routeLimit}";
            ShowTrade();
        }
        finally { updating = false; }
    }

    private void RenderLocation(ComboBox systems, ComboBox orbits, ComboBox terminals,
        string? system, string? orbit, Terminal[] choices, Terminal? selected, bool automatic = false)
    {
        systems.ItemsSource = planner.Terminals.Select(t => t.StarSystemName).Distinct().Order().ToArray();
        systems.SelectedItem = system;
        systems.IsEnabled = !automatic;
        var available = planner.Terminals.Where(t => t.StarSystemName == system)
            .Select(t => t.GetOrbit()).DistinctBy(o => o.Key).OrderBy(o => o.Name).ToArray();
        orbits.ItemsSource = available;
        orbits.SelectedItem = available.FirstOrDefault(o => o.Key == orbit);
        orbits.IsEnabled = !automatic && available.Length > 0;
        terminals.ItemsSource = choices;
        terminals.SelectedItem = selected;
        terminals.IsEnabled = choices.Length > 1 || (choices.Length == 1 && selected == null);
    }

    private void ShowTrade()
    {
        ageMinute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        var route = planner.Active;
        var fetched = planner.Book.FetchedAt;
        if (refresh == null) Sync.Text = fetched == null ? "Offline" : Routes.Age(fetched.Value);
        Overlay.Update(planner, SourceLabel);
        Recommendation.IsVisible = route != null;
        if (route == null)
        {
            ShowEmptyTrade(hasMarket: fetched != null);
            return;
        }
        EmptyCard.IsVisible = false;
        Rank.Text = route == planner.Ranked[0] ? "HIGHEST ESTIMATED PROFIT" : "SELECTED ROUTE";
        Commodity.Text = route.Commodity;
        Source.Text = $"{route.Volume}  ·  {route.ProviderName}" + (route.Local ? "  ·  Includes your price report" : " market prices");
        BuyAt.Text = route.Origin.Name;
        SellAt.Text = route.Destination.Name;
        BuyPrice.Text = $"{route.Buy:#,0.##} aUEC / SCU";
        SellPrice.Text = $"{route.Sell:#,0.##} aUEC / SCU";
        Profit.Text = route.Earnings;
        MarginValue.Text = route.Return;
        Cost.Text = $"Purchase cost    {route.Cost:#,0.##} aUEC";
        Revenue.Text = $"Sale revenue    {route.Sell * route.Quantity:#,0.##} aUEC";
        Reports.Text = $"Buy report  {Routes.Age(route.BuyTime)}      ·      Sell report  {Routes.Age(route.SellTime)}      ·      " +
            (route.UnknownStock ? "Stock or demand unknown" : "Within reported stock and demand");
    }

    private void ShowEmptyTrade(bool hasMarket)
    {
        var waitingForLocation = planner.Automatic && planner.Telemetry.Name == null;
        var telemetryConfigured = settings.TelemetryProfile.Length > 0 || settings.SessionPassphrase.Length > 0;
        EmptyCard.IsVisible = !(waitingForLocation && telemetryConfigured);
        if (!EmptyCard.IsVisible) return;

        Setup.IsVisible = Manual.IsVisible = waitingForLocation;
        if (waitingForLocation)
        {
            EmptyTitle.Text = "Set your starting location";
            EmptyHint.Text = "Enable Game Telemetry in Star Citizen and connect in Settings, or choose a terminal manually.";
        }
        else if (!hasMarket)
        {
            EmptyTitle.Text = "Waiting for market data";
            EmptyHint.Text = $"Refresh to load prices and terminals from {SourceLabel}.";
        }
        else if (planner.Automatic && planner.Choices.Length == 0)
        {
            Manual.IsVisible = true;
            EmptyTitle.Text = "No matching trade terminal";
            EmptyHint.Text = $"No active provider has an available terminal matching {planner.Telemetry.Name}. Choose a terminal manually or wait for the next detection.";
        }
        else (EmptyTitle.Text, EmptyHint.Text) = NoRouteMessage();
    }

    private (string Title, string Hint) NoRouteMessage()
    {
        if (planner.Origin == null)
            return (planner.BothDirections ? "Choose terminal A" : "Choose a buy terminal",
                "Select a star system, orbit and terminal to see profitable routes.");
        if (planner.BetweenTerminals && planner.Destination == null)
            return (planner.BothDirections ? "Choose terminal B" : "Choose a sell terminal",
                "Choose a system, orbit and terminal in the second row to compare commodities.");
        if (planner.Origin.Id == planner.Destination?.Id)
            return ("Choose two different terminals", "Both selections point to the same terminal.");
        if (planner.BetweenTerminals)
            return ("No profitable trades", "Check your cargo, budget and minimum ROI, or choose another terminal.");
        return ("No profitable routes", "Check your cargo space and budget, or adjust the filters to see more destinations.");
    }

    private void LayoutSummary()
    {
        bool narrow = Bounds.Width < 820 || settings.Scale("profit") > 145;
        bool spinners = Bounds.Width >= 820 && settings.Scale("body") < 150;
        Cargo.ShowButtonSpinner = Budget.ShowButtonSpinner = Roi.ShowButtonSpinner = spinners;
        TableHint.IsVisible = !narrow;
        Grid.SetColumnSpan(Journey, narrow ? 2 : 1);
        Grid.SetColumn(ProfitPanel, narrow ? 0 : 1);
        Grid.SetColumnSpan(ProfitPanel, narrow ? 2 : 1);
        Grid.SetRow(ProfitPanel, narrow ? 1 : 0);
        ProfitPanel.Margin = new Thickness(0, narrow ? 16 : 0, 0, 0);
        TelemetryStatus.MaxWidth = Math.Max(165, Bounds.Width - 340);
    }

    private void ToggleCompact(object? sender, RoutedEventArgs e)
    {
        compact = !compact;
        WindowState = WindowState.Normal;
        Width = compact ? 640 : 1120;
        Height = compact ? 630 : 830;
        Compact.Content = compact ? "Expand" : "Compact";
    }

    private async void OpenSource(object? sender, RoutedEventArgs e)
    {
        if (settings.AdditionalSources.Length > 0) await ShowSettings(showPlugins: true);
        else if (Provider(settings.SourceId)?.Website is { } website) await Launcher.LaunchUriAsync(website);
    }
}
