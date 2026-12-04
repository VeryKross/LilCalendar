using System.IO;

namespace LilCalendar.Infrastructure;

internal static class AppPaths
{
    /// <summary>Set <c>LILCALENDAR_HOME</c> to keep settings, cache, and log somewhere else, for example while testing.</summary>
    public static string DataDirectory { get; } =
        Environment.GetEnvironmentVariable("LILCALENDAR_HOME") is { Length: > 0 } custom
            ? Path.GetFullPath(custom)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LilCalendar");

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public static string LogFile => Path.Combine(DataDirectory, "lilcalendar.log");

    public static string CacheDirectory => Path.Combine(DataDirectory, "cache");
}
