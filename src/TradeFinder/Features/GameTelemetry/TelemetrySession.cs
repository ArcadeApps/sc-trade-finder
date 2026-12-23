namespace TradeFinder.Features.GameTelemetry;

internal sealed class TelemetrySession : IDisposable
{
    private TelemetryMonitor? monitor;
    private CancellationTokenSource? connection;
    private TelemetrySnapshot? failure;

    public bool Started => monitor != null;
    public TelemetrySnapshot? Latest => monitor?.Latest ?? failure;

    public void Dispose() => Stop();

    public void Stop()
    {
        connection?.Cancel();
        connection?.Dispose();
        connection = null;
        monitor = null;
        failure = null;
    }

    public async Task ConnectAsync(string gameBasePath, string passphrase)
    {
        Stop();
        connection = new();
        var token = connection.Token;
        var current = monitor = new TelemetryMonitor(gameBasePath, passphrase);
        try { await Task.Run(() => current.Run(token), token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (monitor != current) return;
            Stop();
            failure = new(Status: $"Telemetry stopped ({ex.GetType().Name}) · Check Settings");
        }
    }
}
