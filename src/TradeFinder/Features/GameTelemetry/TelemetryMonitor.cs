using System.Xml;
using Grpc.Core;
using Grpc.Net.Client;
using TradeFinder.Shared;
using TradeFinder.Telemetry;

namespace TradeFinder.Features.GameTelemetry;

internal sealed class TelemetryMonitor(string gameBasePath, string passphrase)
{
    private static readonly TelemetrySnapshot RejectedPassphrase =
        new(Status: "Telemetry passphrase rejected · Check Settings", NeedsSetup: true);
    private volatile TelemetrySnapshot latest = new(Status: "Connecting to Star Citizen…");
    private (string? Profile, string Key)? rejected;
    public TelemetrySnapshot Latest => latest;

    private static string ReadPassphrase(string path)
    {
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var xml = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        while (xml.Read())
            if (xml.NodeType == XmlNodeType.Element && xml.GetAttribute("name") == "GameTelemetryPassphrase")
                return xml.GetAttribute("value") ?? "";
        return "";
    }

    internal static bool Valid(string value) =>
        value.Length is > 0 and <= 128 && value.All(c => c is >= ' ' and <= '~');

    public async Task Run(CancellationToken token)
    {
        if (passphrase.Length == 0 && gameBasePath.Length == 0)
        {
            latest = new(Status: "Set up telemetry in Settings", NeedsSetup: true);
            return;
        }

        using var channel = GrpcChannel.ForAddress("http://127.0.0.1:2942", new GrpcChannelOptions
        {
            HttpHandler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false },
            DisposeHttpClient = true
        });
        var client = new GameTelemetryService.GameTelemetryServiceClient(channel);
        while (!token.IsCancellationRequested && await ConnectOnce(client, token))
            await Task.Delay(TimeSpan.FromSeconds(3), token);
    }

    // Retry transport failures. After rejection wait for a different profile, key or settings.
    internal async Task<bool> ConnectOnce(GameTelemetryService.GameTelemetryServiceClient client, CancellationToken token)
    {
        string key = passphrase;
        string? profile = null;
        if (key.Length == 0)
        {
            try
            {
                profile = GameInstallation.FindProfile(gameBasePath);
                if (profile == null)
                {
                    latest = new(Status: "No game profile found · Check the Star Citizen folder in Settings", NeedsSetup: true);
                    return true;
                }
                key = ReadPassphrase(profile);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException or ArgumentException)
            {
                latest = new(Status: "Cannot read game profile · Check Settings", NeedsSetup: true);
                return true;
            }
        }
        if (!Valid(key))
        {
            latest = new(Status: "Check the game telemetry passphrase in Settings", NeedsSetup: true);
            return true;
        }

        if (rejected == (profile, key))
        {
            latest = RejectedPassphrase;
            return true;
        }
        rejected = null;
        try
        {
            await Stream(client, key, token);
            latest = new(Status: "Telemetry disconnected · Reconnecting…");
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unauthenticated)
        {
            rejected = (profile, key);
            latest = RejectedPassphrase;
            return passphrase.Length == 0;
        }
        catch (RpcException ex)
        {
            latest = new(Status: ex.StatusCode switch
            {
                StatusCode.Unavailable => "Waiting for Star Citizen telemetry",
                StatusCode.Cancelled => "Telemetry timed out · Reconnecting…",
                _ => $"Telemetry error ({ex.StatusCode}) · Reconnecting…"
            });
        }
        return true;
    }

    private async Task Stream(GameTelemetryService.GameTelemetryServiceClient client, string key, CancellationToken token)
    {
        var headers = new Metadata { { "authorization", "Bearer " + key } };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var call = client.TelemetryStream(new(), headers, cancellationToken: timeout.Token);
        // Renew on each frame so a stalled connection cannot leave an old origin active.
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (await call.ResponseStream.MoveNext(CancellationToken.None))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            latest = TelemetrySnapshot.From(call.ResponseStream.Current);
        }
    }
}
