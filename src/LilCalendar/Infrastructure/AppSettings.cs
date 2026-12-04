using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LilCalendar.Infrastructure;

/// <summary>Per-user settings stored in <c>%LOCALAPPDATA%\LilCalendar\settings.json</c>.</summary>
internal sealed class AppSettings
{
    public const string DefaultTenant = "organizations";

    /// <summary>The application (client) ID of the user's own Microsoft Entra app registration.</summary>
    public string? ClientId { get; set; }

    /// <summary>A tenant ID or domain. Single-tenant registrations need the tenant, not <c>organizations</c>.</summary>
    public string? TenantId { get; set; }

    public double? Width { get; set; }

    public double? Height { get; set; }

    /// <summary>MSAL's home account identifier for the connected account.</summary>
    public string? HomeAccountId { get; set; }

    /// <summary>True after an explicit sign-out, so that the next launch doesn't silently reconnect.</summary>
    public bool SignedOut { get; set; }

    [JsonIgnore]
    public string EffectiveTenant => string.IsNullOrWhiteSpace(TenantId) ? DefaultTenant : TenantId.Trim();

    [JsonIgnore]
    public bool IsConfigured => Guid.TryParse(ClientId, out _);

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
