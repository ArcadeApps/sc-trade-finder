using Xunit;

namespace TradeFinder.Tests;

public class GameLogTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory();
    public void Dispose() => temp.Delete(true);
    private static string Inventory(string raw) =>
        $"<now> <RequestLocationInventory> Player[Pilot] requested inventory for Location[{raw}]\r\n";

    [Theory]
    [InlineData("Nyx_Levski", "Levski")]
    [InlineData("AsteroidClusterBase_Nyx_Social_Keeger_002", "People's Service Station Delta")]
    [InlineData("RR_P6", "Ruin Station")]
    [InlineData("Stanton1_Lorville", "Lorville")]
    [InlineData("RR_ARC_L1", "ARC-L1 Wide Forest Station")]
    public void RecognizedLocationsPersistAcrossUnknownEventsAndDisconnects(string raw, string name)
    {
        var parser = new LocationParser();
        parser.Read("<Channel Created> nickname=\"Pilot\"");
        parser.Read(Inventory(raw));
        parser.Read(Inventory("Nyx_Levski").Replace("Pilot", "Other"));
        parser.Read(Inventory("Unknown").Replace("now", "later"));
        parser.Read("<Channel Disconnected> gamerules=\"SC_Frontend\"");
        Assert.Equal(new Location(name, raw, Time: "now", Session: "Online"), parser.State);
        parser.Read("<Channel Disconnected> gamerules=\"SC_Default\"");
        Assert.Equal("Offline", parser.State.Session);
        Assert.Equal(name, parser.State.Name);
        parser.Read("<Join PU>");
        Assert.Null(parser.State.Name);
        Assert.Null(parser.State.Time);
    }

    [Fact]
    public void NumericIdsResolveAndNamesOnlyRetainMatchingIds()
    {
        var parser = new LocationParser();
        parser.Read("<now> <Update Inventory Location> Player [Pilot] Location [0] -> [3723364946]");
        Assert.Equal("Levski", parser.State.Name);
        parser.Read(Inventory("Nyx_Levski"));
        Assert.Equal("3723364946", parser.State.Id);
        parser.Read("<later> <Update Inventory Location> Player [Pilot] Location [0] -> [1123010922]");
        Assert.Equal("People's Service Station Delta", parser.State.Name);
        Assert.Null(parser.State.Raw);
        parser.Read(Inventory("RR_ARC_L1"));
        Assert.Null(parser.State.Id);
    }

    [Fact]
    public void WatcherFollowsPartialWritesRotationTruncationAndGameRestart()
    {
        var path = Path.Combine(temp.FullName, "Game.log");
        var monitor = new LogMonitor(path);
        Assert.Equal("Waiting for Star Citizen", monitor.Poll(false).Label);
        Assert.Equal("Waiting for Game.log to appear", monitor.Poll(true).Label);
        var line = Inventory("RR_P6");
        File.WriteAllText(path, Inventory("Nyx_Levski") + line[..^5]);
        Assert.Equal("Levski", monitor.Poll(true).Name);
        File.AppendAllText(path, line[^5..]);
        Assert.Equal("Ruin Station", monitor.Poll(true).Name);
        File.WriteAllText(path + ".new", Inventory("RR_ARC_L1"));
        File.Move(path + ".new", path, true);
        Assert.Equal("ARC-L1 Wide Forest Station", monitor.Poll(true).Name);
        File.WriteAllText(path, "New session\n");
        Assert.Null(monitor.Poll(true).Name);
        File.AppendAllText(path, line);
        Assert.Null(monitor.Poll(false).Name);
        Assert.Equal("Ruin Station", monitor.Poll(true).Name);
    }

    [Theory]
    [InlineData("Wine64", "launcher\0C:\\Games\\StarCitizen.exe", false)]
    [InlineData("Other", "FakeStarCitizen.exe", false)]
    [InlineData("wine64", "C:\\Games\\StarCitizen.exe\0-other", true)]
    [InlineData("wine64", "/games/starcitizen.exe", true)]
    [InlineData("StarCitizen.exe", "wine64", true)]
    public void ProcessScanOnlyChecksNameAndArgvZero(string name, string command, bool expected)
    {
        temp.CreateSubdirectory("101");
        var pid = temp.CreateSubdirectory("102");
        File.WriteAllText(Path.Combine(pid.FullName, "comm"), name);
        File.WriteAllText(Path.Combine(pid.FullName, "cmdline"), command);
        Assert.Equal(expected, LogMonitor.Running(temp.FullName));
    }
}
