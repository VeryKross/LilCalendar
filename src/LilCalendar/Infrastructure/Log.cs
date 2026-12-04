using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace LilCalendar.Infrastructure;

/// <summary>
/// A tiny diagnostic log with startup timings. It records states, counts, and durations only:
/// never event titles, locations, account names, or tokens.
/// </summary>
internal static class Log
{
    private const long MaxBytes = 512 * 1024;

    private static readonly Lock Gate = new();
    private static readonly DateTime ProcessStartUtc = GetProcessStart();
    private static bool checkedSize;

    public static TimeSpan SinceProcessStart => DateTime.UtcNow - ProcessStartUtc;

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message}: {exception.GetType().Name} (0x{exception.HResult:X8})");

    private static void Write(string level, string message)
    {
        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"{DateTimeOffset.Now:yyyy-MM-dd'T'HH:mm:ss.fffzzz} [{level}] +{SinceProcessStart.TotalMilliseconds:0}ms {message}{Environment.NewLine}");

        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDirectory);
                if (!checkedSize)
                {
                    checkedSize = true;
                    var file = new FileInfo(AppPaths.LogFile);
                    if (file.Exists && file.Length > MaxBytes)
                    {
                        File.Move(file.FullName, AppPaths.LogFile + ".old", overwrite: true);
                    }
                }

                File.AppendAllText(AppPaths.LogFile, line);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static DateTime GetProcessStart()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            return process.StartTime.ToUniversalTime();
        }
        catch (Exception)
        {
            return DateTime.UtcNow;
        }
    }
}
