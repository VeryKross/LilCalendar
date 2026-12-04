using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LilCalendar.Core.Caching;

/// <summary>The last successfully loaded events for one date, as seen from one time zone.</summary>
public sealed record DaySnapshot(DateOnly Date, string ZoneId, DateTimeOffset FetchedAt, IReadOnlyList<CalendarEvent> Events);

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(DaySnapshot))]
internal sealed partial class SnapshotJsonContext : JsonSerializerContext;

/// <summary>
/// Stores one protected file per calendar and date so that the last known day can be shown instantly at launch.
/// Protection is supplied by the caller (DPAPI in the app). Any unreadable file is treated as a cache miss.
/// </summary>
public sealed class SnapshotStore(string rootDirectory, Func<byte[], byte[]> protect, Func<byte[], byte[]> unprotect)
{
    public string RootDirectory { get; } = rootDirectory;

    /// <summary>A short, stable, path-safe key for a calendar that does not reveal its identifier (such as its link).</summary>
    public static string CalendarKeyFor(string calendarId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(calendarId));
        return Convert.ToHexStringLower(hash.AsSpan(0, 8));
    }

    public DaySnapshot? Load(string calendarKey, DateOnly date)
    {
        var path = PathFor(calendarKey, date);
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var json = unprotect(File.ReadAllBytes(path));
            var snapshot = JsonSerializer.Deserialize(json, SnapshotJsonContext.Default.DaySnapshot);
            return snapshot is not null && snapshot.Date == date && snapshot.Events is not null ? snapshot : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    public bool Save(string calendarKey, DaySnapshot snapshot)
    {
        var path = PathFor(calendarKey, snapshot.Date);
        var temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var json = JsonSerializer.SerializeToUtf8Bytes(snapshot, SnapshotJsonContext.Default.DaySnapshot);
            File.WriteAllBytes(temp, protect(json));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            TryDelete(temp);
            return false;
        }
    }

    /// <summary>Deletes snapshots for dates outside <paramref name="keepFrom"/>..<paramref name="keepTo"/>.</summary>
    public void Purge(string calendarKey, DateOnly keepFrom, DateOnly keepTo)
    {
        var directory = DirectoryFor(calendarKey);
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(directory))
        {
            var name = Path.GetFileName(file);
            var keep = name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) &&
                DateOnly.TryParseExact(name[..^4], "yyyy-MM-dd", out var date) &&
                date >= keepFrom && date <= keepTo;
            if (!keep)
            {
                TryDelete(file);
            }
        }
    }

    public void Clear(string calendarKey)
    {
        try
        {
            var directory = DirectoryFor(calendarKey);
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private string DirectoryFor(string calendarKey)
    {
        if (calendarKey.Length == 0 || !calendarKey.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException("The calendar key must be a simple identifier.", nameof(calendarKey));
        }

        return Path.Combine(RootDirectory, calendarKey);
    }

    private string PathFor(string calendarKey, DateOnly date) =>
        Path.Combine(DirectoryFor(calendarKey), $"{date:yyyy-MM-dd}.bin");

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
