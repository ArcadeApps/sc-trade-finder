namespace TradeFinder.Shared;

internal static class GameInstallation
{
    private static readonly string Profile = Path.Combine("client", "0", "Profiles", "default", "attributes.xml");

    public static string? FindProfile(string basePath)
    {
        // The game writes its log during play, while profile changes can be infrequent.
        return Directory.EnumerateDirectories(basePath)
            .Select(env => (Environment: env, Profile: ProfileIn(env)))
            .Where(item => item.Profile != null)
            .OrderByDescending(item => File.GetLastWriteTimeUtc(Path.Combine(item.Environment, "Game.log")))
            .ThenByDescending(item => File.GetLastWriteTimeUtc(item.Profile!))
            .ThenByDescending(item => Path.GetFileName(item.Environment).Equals("LIVE", StringComparison.OrdinalIgnoreCase))
            .ThenBy(item => item.Environment, StringComparer.Ordinal)
            .Select(item => item.Profile)
            .FirstOrDefault();
    }

    public static string? ProfileIn(string environment)
    {
        var path = Path.Combine(environment, "user", Profile);
        if (File.Exists(path)) return path;
        path = Path.Combine(environment, "USER", Profile);
        return File.Exists(path) ? path : null;
    }

    // Migrate saved file paths even when the game drive is offline.
    public static string BasePathFromFile(string? path, bool log)
    {
        if (string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path)) return "";
        var suffix = log ? "Game.log" : Path.Combine("user", Profile);
        foreach (var part in suffix.Split(Path.DirectorySeparatorChar).Reverse())
        {
            if (!string.Equals(Path.GetFileName(path), part, StringComparison.OrdinalIgnoreCase)) return "";
            path = Path.GetDirectoryName(path);
        }
        return Path.GetDirectoryName(path) ?? "";
    }
}
