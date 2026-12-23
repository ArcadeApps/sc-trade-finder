using Grpc.Core;
using TradeFinder.Features.GameTelemetry;
using TradeFinder.Features.RoutePlanning;
using TradeFinder.Shared;
using TradeFinder.Telemetry;
using Xunit;

namespace TradeFinder.Tests;

public class TelemetryTests
{
    private static TelemetryStreamResponse InGame() => new()
    {
        Game = new() { State = GameState.InGame },
        Actor = new()
        {
            State = new()
            {
                UecBalance = 375,
                Location = new()
                {
                    Hierarchy =
                    {
                        new LocationName { Id = "StantonSolarSystem", DisplayName = "Stanton System" },
                        new LocationName { Id = "StantonStar", DisplayName = "Stanton" },
                        new LocationName { Id = "Stanton3", DisplayName = "ArcCorp" },
                        new LocationName { Id = "Stanton3_Area18", DisplayName = "Zone 18" }
                    }
                }
            }
        }
    };

    [Fact]
    public void LocationUsesStableIdAndFallsBackToNewDisplayNames()
    {
        var frame = InGame();
        var state = TelemetrySnapshot.From(frame);
        Assert.Equal("Area18", state.Name);
        Assert.Equal("Stanton", state.SystemName);
        Assert.Equal("Stanton System → Stanton → ArcCorp → Area18", state.Hierarchy);
        Assert.Equal(375, state.Balance);
        var planner = new Planner(new());
        planner.SetMarket(SampleMarket.Create());
        planner.Detect(state);
        Assert.Equal(2, planner.Choices.Length);
        planner.Detect(state with { SystemName = "Pyro" });
        Assert.Empty(planner.Choices);
        var places = frame.Actor.State.Location.Hierarchy;
        places[^1] = new() { Id = "new", DisplayName = "New station" };
        Assert.Equal("New station", TelemetrySnapshot.From(frame).Name);
        places.Clear();
        Assert.Null(TelemetrySnapshot.From(frame).Name);
        Assert.Equal(375, TelemetrySnapshot.From(frame).Balance);
    }

    [Fact]
    public void SessionChangesClearLiveDataAndAutomaticRoutes()
    {
        var frame = InGame();
        var planner = new Planner(new() { UseLiveBalance = true, Budget = 650 });
        planner.SetMarket(SampleMarket.Create());
        planner.Detect(TelemetrySnapshot.From(frame));
        Assert.Equal(3, planner.Active?.Quantity);
        frame.Actor.State.UecBalance = 0;
        planner.Detect(TelemetrySnapshot.From(frame));
        Assert.Null(planner.Active);
        foreach (var state in new[] { GameState.Loading, GameState.FrontEnd, GameState.Unspecified })
        {
            frame.Game.State = state;
            planner.Detect(TelemetrySnapshot.From(frame));
            Assert.Null(planner.Telemetry.Name);
            Assert.Null(planner.Telemetry.Balance);
            Assert.Empty(planner.Choices);
            Assert.Equal(650, planner.Budget);
        }
        frame.Game.State = GameState.InGame;
        frame.Actor = null;
        Assert.Null(TelemetrySnapshot.From(frame).Balance);
    }

    [Fact]
    public void ManualOriginAndBudgetSurviveLiveUpdatesAndDisconnect()
    {
        var settings = new Settings { FilterMode = "advanced", Origin = 1, Budget = 600 };
        var planner = new Planner(settings);
        planner.SetMarket(SampleMarket.Create());
        var state = new TelemetrySnapshot("Elsewhere", Balance: 205);
        planner.Detect(state);
        Assert.Equal(6, planner.Active?.Quantity);
        settings.UseLiveBalance = true;
        planner.Calculate(true);
        Assert.Equal(2, planner.Active?.Quantity);
        planner.Detect(state with { Balance = 410 });
        Assert.Equal(4, planner.Active?.Quantity);
        planner.Detect(new(Status: "Disconnected"));
        Assert.Equal(6, planner.Active?.Quantity);
        Assert.Equal(600, settings.Budget);
        Assert.Equal(1, planner.Origin?.Id);
    }

    [Fact]
    public void FlightDataIsOptionalAndClearsWhenLeavingTheShip()
    {
        var frame = InGame();
        frame.Vehicle = new()
        {
            State = new()
            {
                ClassName = "Test ship",
                Flight = new() { Instruments = new() { HydrogenFuel = 0.75f, QuantumFuel = 0 } },
                QuantumTravel = new() { Destination = new() { DisplayName = "Orison" }, EtaSeconds = 13.2f }
            }
        };
        var snapshot = TelemetrySnapshot.From(frame);
        Assert.Contains("Test ship", snapshot.Overlay);
        Assert.Contains("75", snapshot.Overlay);
        Assert.Contains("QT 0", snapshot.Overlay);
        Assert.Equal("→ Orison  ·  ETA 14s", snapshot.Travel);
        frame.Vehicle = null;
        Assert.Equal("Area18", TelemetrySnapshot.From(frame).Overlay);
    }

    [Fact]
    public void ShipCapacityUsesClassAndSurvivesWalkingToATerminal()
    {
        var settings = new Settings { Cargo = 13, FilterMode = "advanced", Origin = 1 };
        var planner = new Planner(settings);
        planner.SetMarket(SampleMarket.Create());
        var frame = InGame();
        frame.Vehicle = new()
        {
            State = new()
            {
                ClassName = "DRAK_Cutter", Name = "Localized ship",
                Flight = new() { Instruments = new() { HydrogenFuel = 0.75f } }
            }
        };
        planner.Detect(TelemetrySnapshot.From(frame));
        Assert.Equal("Localized ship", planner.ShipName);
        Assert.Equal(4, planner.Active?.Quantity);
        planner.SetCargo(2);
        frame.Vehicle.State.Flight.Instruments.HydrogenFuel = 0.5f;
        planner.Detect(TelemetrySnapshot.From(frame));
        Assert.Equal(2, planner.Active?.Quantity);
        frame.Vehicle = null;
        planner.Detect(TelemetrySnapshot.From(frame));
        Assert.Null(planner.Telemetry.Vehicle);
        Assert.Equal(2, planner.Cargo);
        Assert.Equal(4, planner.Capacity);

        frame.Vehicle = new() { State = new() { ClassName = "DRAK_Cutlass_Red" } };
        planner.Detect(TelemetrySnapshot.From(frame));
        Assert.Equal(12, planner.Active?.Quantity);
        frame.Vehicle.State.ClassName = "DRAK_Cutlass_Steel";
        planner.Detect(TelemetrySnapshot.From(frame));
        Assert.Null(planner.Active);
        frame.Vehicle.State.ClassName = "Unknown";
        planner.Detect(TelemetrySnapshot.From(frame));
        Assert.Null(planner.Ship);
        Assert.Equal(13, planner.Active?.Quantity);
        Assert.Equal(13, settings.Cargo);
    }

    [Fact]
    public void ModuleChoiceBelongsToTheShipClassAndSurvivesDisconnect()
    {
        var settings = new Settings { Cargo = 100, ShipModules = { ["RSI_Galaxy"] = "Obsolete" } };
        var planner = new Planner(settings);
        var galaxy = new TelemetrySnapshot("Area18", VehicleClass: "RSI_Galaxy");
        planner.Detect(galaxy);
        Assert.Null(planner.Module);
        Assert.Equal(64, planner.Cargo);
        planner.SelectModule(planner.Ship!.Modules.Single(m => m.Name == "Medical"));
        Assert.Equal(68, planner.Cargo);
        planner.Detect(galaxy with { VehicleClass = "AEGS_Retaliator" });
        Assert.Equal(0, planner.Cargo);
        planner.SelectModule(planner.Ship!.Modules.Single(m => m.Name == "Front and rear cargo"));
        Assert.Equal(74, planner.Cargo);
        planner.Detect(new(Status: "Disconnected"));
        Assert.Null(planner.Ship);
        Assert.Equal(100, planner.Cargo);
        planner.Detect(galaxy with { VehicleClass = "rsi_galaxy" });
        Assert.Equal(68, planner.Cargo);
    }

    [Fact]
    public async Task StoppingSessionClearsTheLastSnapshot()
    {
        var session = new TelemetrySession();
        await session.ConnectAsync("", "");
        Assert.True(session.Started);
        Assert.Equal("Set up telemetry in Settings", session.Latest?.Status);
        session.Stop();
        Assert.False(session.Started);
        Assert.Null(session.Latest);
    }

    [Fact]
    public async Task DisabledAndMissingProfilesReportSetupStatus()
    {
        var disabled = new TelemetryMonitor("", "");
        await disabled.Run(CancellationToken.None);
        Assert.Contains("Set up", disabled.Latest.Label);
        using var cancel = new CancellationTokenSource();
        var missing = new TelemetryMonitor(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()), "");
        var task = missing.Run(cancel.Token);
        Assert.Contains("Cannot read", missing.Latest.Label);
        Assert.True(missing.Latest.NeedsSetup);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    private sealed class FakeClient : GameTelemetryService.GameTelemetryServiceClient, IAsyncStreamReader<TelemetryStreamResponse>
    {
        public readonly List<string?> Headers = [];
        public StatusCode Result = StatusCode.Unauthenticated;
        public TelemetryStreamResponse Current => InGame();
        public Action? OnFrame;
        private bool sent;

        public override AsyncServerStreamingCall<TelemetryStreamResponse> TelemetryStream(
            TelemetryStreamRequest request, CallOptions options)
        {
            Headers.Add(options.Headers?.GetValue("authorization"));
            sent = false;
            return new(this, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new(), () => { });
        }

        public Task<bool> MoveNext(CancellationToken cancellationToken)
        {
            if (sent) OnFrame?.Invoke();
            if (sent || Result == StatusCode.Unauthenticated) throw new RpcException(new Status(Result, "Test"));
            sent = true;
            return Task.FromResult(true);
        }
    }

    private static string WriteProfile(string game, string environment, string user, string key)
    {
        var folder = Directory.CreateDirectory(Path.Combine(game, environment, user, "client", "0", "Profiles", "default"));
        var path = Path.Combine(folder.FullName, "attributes.xml");
        File.WriteAllText(path,
            $"""<Attributes><Attr name="GameTelemetryPassphrase" value="{key}" /></Attributes>""");
        return path;
    }

    [Fact]
    public async Task ReconnectScansEnvironmentsUsingLogActivityThenProfileTimestamps()
    {
        var game = Directory.CreateTempSubdirectory();
        try
        {
            var token = TestContext.Current.CancellationToken;
            var client = new FakeClient();
            var monitor = new TelemetryMonitor(game.FullName, "");
            Assert.True(await monitor.ConnectOnce(client, token));
            Assert.True(monitor.Latest.NeedsSetup);
            Assert.Empty(client.Headers);

            var live = WriteProfile(game.FullName, "LIVE", "user", "live");
            var ptu = WriteProfile(game.FullName, "PTU", "USER", "ptu");
            var now = DateTime.UtcNow;
            File.SetLastWriteTimeUtc(live, now.AddDays(-2));
            File.SetLastWriteTimeUtc(ptu, now.AddDays(-1));
            Assert.True(await monitor.ConnectOnce(client, token));
            Assert.Contains("rejected", monitor.Latest.Label);

            client.Result = StatusCode.Unavailable;
            var liveLog = Path.Combine(game.FullName, "LIVE", "Game.log");
            var ptuLog = Path.Combine(game.FullName, "PTU", "Game.log");
            File.WriteAllText(liveLog, "");
            File.WriteAllText(ptuLog, "");
            File.SetLastWriteTimeUtc(liveLog, now.AddHours(-2));
            File.SetLastWriteTimeUtc(ptuLog, now.AddHours(-3));
            Assert.True(await monitor.ConnectOnce(client, token));
            File.SetLastWriteTimeUtc(ptuLog, now);
            Assert.True(await monitor.ConnectOnce(client, token));
            Assert.Equal(["Bearer ptu", "Bearer live", "Bearer ptu"], client.Headers);
        }
        finally { game.Delete(true); }
    }

    [Fact]
    public async Task RejectedKeyWaitsForProfileRotationAndDroppedStreamsClearTheSnapshot()
    {
        var game = Directory.CreateTempSubdirectory();
        try
        {
            WriteProfile(game.FullName, "LIVE", "user", "old");
            var token = TestContext.Current.CancellationToken;
            var client = new FakeClient();
            var monitor = new TelemetryMonitor(game.FullName, "");
            Assert.True(await monitor.ConnectOnce(client, token));
            Assert.Contains("rejected", monitor.Latest.Label);
            Assert.True(monitor.Latest.NeedsSetup);
            Assert.True(await monitor.ConnectOnce(client, token));
            Assert.Equal(["Bearer old"], client.Headers);

            WriteProfile(game.FullName, "LIVE", "user", "new");
            client.Result = StatusCode.Unavailable;
            int frames = 0;
            client.OnFrame = () =>
            {
                Assert.Equal("Area18", monitor.Latest.Name);
                frames++;
            };
            Assert.True(await monitor.ConnectOnce(client, token));
            Assert.Null(monitor.Latest.Name);
            Assert.Null(monitor.Latest.Balance);
            Assert.False(monitor.Latest.NeedsSetup);
            Assert.True(await monitor.ConnectOnce(client, token));
            Assert.Equal(2, frames);
            Assert.Equal(["Bearer old", "Bearer new", "Bearer new"], client.Headers);

            client.Result = StatusCode.Unauthenticated;
            var manual = new TelemetryMonitor("", "override");
            Assert.False(await manual.ConnectOnce(client, token));
            Assert.Equal("Bearer override", client.Headers[^1]);
        }
        finally { game.Delete(true); }
    }

    [Fact]
    public async Task LiveProfileSmokeTest()
    {
        if (Environment.GetEnvironmentVariable("SC_TELEMETRY_SMOKE") != "1") Assert.Skip("Requires a running game.");
        var (settings, market, _) = Storage.Default.Load();
        var monitor = new TelemetryMonitor(settings.GameBasePath, "");
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var task = monitor.Run(cancel.Token);
        try
        {
            for (int i = 0; i < 80 && monitor.Latest.Balance == null && !task.IsCompleted; i++)
                await Task.Delay(100, TestContext.Current.CancellationToken);
            if (task.IsFaulted) await task;
            var live = monitor.Latest;
            Assert.True(live.Balance.HasValue, live.Status);
            var planner = new Planner(new() { UseLiveBalance = true });
            planner.SetMarket(market);
            planner.Detect(live);
            Assert.Equal(live.Balance.Value, planner.Budget);
            TestContext.Current.SendDiagnosticMessage($"Live location: {live.Name}, matching terminals: {planner.Choices.Length}");
        }
        finally
        {
            cancel.Cancel();
            try { await task; }
            catch (OperationCanceledException) { }
        }
    }
}
