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
    private bool updating, loading, compact;
    private long ageMinute;
    internal OverlayWindow Overlay { get; }

    public MainWindow() : this(Storage.Default) { }

    internal MainWindow(Storage storage) : this(storage, storage.Load()) { }

    internal MainWindow(Storage storage, (Settings Settings, Market? Market, string? Warning) state)
    {
        this.storage = storage;
        (settings, var cache, var warning) = state;
        planner = new(settings);
        planner.SetMarket(cache);
        ApplyFonts();
        InitializeComponent();
        Overlay = new(settings.Overlay, Notify);
        if (warning != null) Notify(warning);
        Cargo.Value = settings.Cargo;
        Budget.Value = settings.Budget;
        Roi.Value = settings.MinRoi;
        Automatic.IsChecked = settings.LocationMode == "auto";
        SameSystem.IsChecked = settings.SameSystem;
        Simple.Click += (_, _) => Change(() => { settings.FilterMode = "simple"; planner.Calculate(); });
        Advanced.Click += (_, _) => Change(() => { settings.FilterMode = "advanced"; planner.Calculate(); });
        Manual.Click += (_, _) => Change(() =>
        {
            settings.FilterMode = "advanced";
            settings.LocationMode = "manual";
            Automatic.IsChecked = false;
            planner.Calculate();
        });
        Automatic.IsCheckedChanged += (_, _) => Change(() =>
        {
            settings.LocationMode = Automatic.IsChecked == true ? "auto" : "manual";
            planner.Calculate();
        });
        SameSystem.IsCheckedChanged += (_, _) => Change(() =>
        {
            settings.SameSystem = SameSystem.IsChecked == true;
            planner.Calculate();
        });
        Systems.SelectionChanged += (_, _) =>
        {
            if (Systems.SelectedItem is string system) Change(() => planner.SelectSystem(system));
        };
        Orbits.SelectionChanged += (_, _) =>
        {
            if (Orbits.SelectedItem is Orbit orbit) Change(() => planner.SelectOrbit(orbit.Key));
        };
        Terminals.SelectionChanged += (_, _) =>
        {
            if (Terminals.SelectedItem is Terminal terminal) Change(() => planner.SelectTerminal(terminal.Id));
        };
        foreach (var field in new[] { Cargo, Budget, Roi })
            field.ValueChanged += (_, _) => Change(() =>
            {
                settings.Cargo = Cargo.Value ?? 0;
                if (field == Budget && !planner.LiveBudget) settings.Budget = Budget.Value ?? 0;
                settings.MinRoi = Roi.Value ?? 0;
                planner.Calculate(field != Roi);
            });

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

    internal void Start()
    {
        Overlay.Start(settings.ExperimentalWayland);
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
            Overlay.Update(planner);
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

    private async Task RefreshMarket()
    {
        if (loading) return;
        loading = true;
        Refresh.IsEnabled = false;
        MarketError.IsVisible = false;
        Sync.Text = "Syncing…";
        try
        {
            var market = await Market.Download(lifetime.Token);
            planner.SetMarket(market);
            try { await Task.Run(() => storage.SaveMarket(market)); }
            catch (Exception ex) { Notify($"Could not cache the market. {ex.Message}"); }
        }
        catch (Exception ex)
        {
            MarketError.IsVisible = true;
            MarketError.Text = $"UEX refresh failed. {ex.Message} " +
                (planner.Market == null ? "Check your connection and retry." : "Showing cached data.");
        }
        finally
        {
            loading = false;
            Refresh.IsEnabled = true;
            if (!lifetime.IsCancellationRequested) RenderPlanner();
        }
    }

    private void RenderPlanner()
    {
        updating = true;
        try
        {
            LayoutSummary();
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
            Systems.ItemsSource = planner.Terminals.Select(t => t.StarSystemName).Distinct().Order().ToArray();
            var system = auto ? planner.Origin?.StarSystemName ?? planner.Choices.FirstOrDefault()?.StarSystemName : settings.StarSystem;
            Systems.SelectedItem = system;
            Systems.IsEnabled = !auto;
            var orbits = planner.Terminals.Where(t => t.StarSystemName == system)
                .Select(t => t.GetOrbit()).DistinctBy(o => o.Key).OrderBy(o => o.Name).ToArray();
            Orbits.ItemsSource = orbits;
            var key = auto ? (planner.Origin ?? planner.Choices.FirstOrDefault())?.GetOrbit().Key : settings.Orbit;
            Orbits.SelectedItem = orbits.FirstOrDefault(o => o.Key == key);
            Orbits.IsEnabled = !auto && orbits.Length > 0;
            Terminals.ItemsSource = planner.Choices;
            Terminals.SelectedItem = planner.Origin;
            Terminals.IsEnabled = planner.Choices.Length > 1;
            Import.IsEnabled = planner.Market != null;
            History.Content = $"Price overrides ({settings.Observations.Count})";
            Count.Text = $"Available routes   {planner.Ranked.Length:N0}";
            Table.IsVisible = planner.Ranked.Length > 0;
            RouteList.ItemsSource = planner.Ranked.Take(30).ToArray();
            RouteList.SelectedItem = planner.Active;
            if (planner.Ranked.Length > 30) Count.Text += "  ·  Top 30";
            ShowTrade();
        }
        finally { updating = false; }
    }

    private void ShowTrade()
    {
        ageMinute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        var route = planner.Active;
        var market = planner.Market;
        if (!loading) Sync.Text = market == null ? "Offline" : Routes.Age(market.FetchedAt);
        Overlay.Update(planner);
        Recommendation.IsVisible = route != null;
        var waitingForLocation = planner.Automatic && planner.Telemetry.Name == null;
        var telemetryConfigured = settings.TelemetryProfile.Length > 0 || settings.SessionPassphrase.Length > 0;
        EmptyCard.IsVisible = route == null && !(waitingForLocation && telemetryConfigured);
        if (route == null)
        {
            if (!EmptyCard.IsVisible) return;
            Setup.IsVisible = Manual.IsVisible = waitingForLocation;
            if (planner.Automatic && planner.Choices.Length == 0 && market != null && planner.Telemetry.Name is { } location)
            {
                Manual.IsVisible = true;
                EmptyTitle.Text = "No matching trade terminal";
                EmptyHint.Text = $"UEX has no available terminal matching {location}. Choose a terminal manually or wait for the next detection.";
                return;
            }
            (EmptyTitle.Text, EmptyHint.Text) = waitingForLocation
                ? ("Set your starting location", "Enable Game Telemetry in Star Citizen and connect in Settings, or choose a terminal manually.")
                : market == null ? ("Waiting for market data", "Refresh to load prices and terminals from UEX.")
                : planner.Origin == null ? ("Choose a buy terminal", "Select a star system, orbit and terminal to see profitable routes.")
                : ("No profitable routes", "Check your cargo space and budget, or adjust the filters to see more destinations.");
            return;
        }
        Rank.Text = route == planner.Ranked[0] ? "HIGHEST ESTIMATED PROFIT" : "SELECTED ROUTE";
        Commodity.Text = route.Commodity;
        Source.Text = $"{route.Volume}  ·  " + (route.Local ? "Includes your price report" : "UEX market prices");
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

    private async void OpenUex(object? sender, RoutedEventArgs e) =>
        await Launcher.LaunchUriAsync(new Uri("https://uexcorp.space"));
}
