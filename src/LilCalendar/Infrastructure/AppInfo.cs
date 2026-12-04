using System.Reflection;

namespace LilCalendar.Infrastructure;

/// <summary>The running version and where the project lives. Both are stamped in at build time (see Directory.Build.props).</summary>
internal static class AppInfo
{
    private static readonly Assembly Assembly = typeof(AppInfo).Assembly;

    public static Version Version { get; } = Assembly.GetName().Version ?? new Version(0, 0, 0, 0);

    /// <summary>The version people see, such as 1.0.12.</summary>
    public static string DisplayVersion { get; } = Version.ToString(3);

    /// <summary>The version plus the commit it was built from, for the log.</summary>
    public static string InformationalVersion { get; } =
        Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? DisplayVersion;

    /// <summary>The GitHub repository (owner/name) that releases come from.</summary>
    public static string Repository { get; } =
        Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "LilCalendarRepository")?.Value
        ?? "VeryKross/LilCalendar";

    public static string UserAgent { get; } = $"LilCalendar/{DisplayVersion}";

    public static Uri ProjectPage { get; } = new($"https://github.com/{Repository}");

    public static Uri Releases { get; } = new($"https://github.com/{Repository}/releases");

    public static Uri UserGuide { get; } = new($"https://github.com/{Repository}/blob/main/docs/user-guide.md");

    public static Uri ConnectHelp { get; } = new($"https://github.com/{Repository}/blob/main/docs/user-guide.md#connect-your-calendar");

    public static Uri License { get; } = new($"https://github.com/{Repository}/blob/main/LICENSE");
}
