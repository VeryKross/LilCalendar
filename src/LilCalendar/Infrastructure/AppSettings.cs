using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LilCalendar.Infrastructure;

/// <summary>Per-user settings stored in <c>%LOCALAPPDATA%\LilCalendar\settings.json</c>.</summary>
internal sealed class AppSettings
{
    /// <summary>
    /// The published calendar (ICS) link, encrypted for the current Windows user. Anyone with the link can
    /// read the calendar, so it is never stored or logged in plain text.
    /// </summary>
    public string? CalendarUrlProtected { get; set; }

    public double? Width { get; set; }

    public double? Height { get; set; }

    [JsonIgnore]
    public bool IsConfigured => GetCalendarUrl() is not null;

    public Uri? GetCalendarUrl()
    {
        if (string.IsNullOrEmpty(CalendarUrlProtected))
        {
            return null;
        }

        try
        {
            var text = Encoding.UTF8.GetString(DataProtection.Unprotect(Convert.FromBase64String(CalendarUrlProtected)));
            return Uri.TryCreate(text, UriKind.Absolute, out var url) ? url : null;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            Log.Warn($"The saved calendar link couldn't be read ({ex.GetType().Name}).");
            return null;
        }
    }

    public void SetCalendarUrl(Uri? url) =>
        CalendarUrlProtected = url is null
            ? null
            : Convert.ToBase64String(DataProtection.Protect(Encoding.UTF8.GetBytes(url.AbsoluteUri)));

    public static AppSettings Load()
    {
        try
        {
            using var stream = File.OpenRead(AppPaths.SettingsFile);
            return JsonSerializer.Deserialize(stream, AppSettingsJsonContext.Default.AppSettings) ?? new AppSettings();
        }
        catch (FileNotFoundException)
        {
        }
        catch (DirectoryNotFoundException)
        {
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Settings couldn't be read; using defaults ({ex.GetType().Name}).");
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            var temp = AppPaths.SettingsFile + ".tmp";
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this, AppSettingsJsonContext.Default.AppSettings));
            File.Move(temp, AppPaths.SettingsFile, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Settings couldn't be saved", ex);
        }
    }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class AppSettingsJsonContext : JsonSerializerContext;
