using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace LilCalendar.Core.Graph;

public sealed record GraphEventPage(IReadOnlyList<CalendarEvent> Events, string? NextLink);

/// <summary>Parses Microsoft Graph <c>calendarView</c> responses into <see cref="CalendarEvent"/> values.</summary>
public static class GraphEventParser
{
    private static readonly ConcurrentDictionary<string, TimeZoneInfo?> ZoneCache = new(StringComparer.OrdinalIgnoreCase);

    public static void ClearZoneCache() => ZoneCache.Clear();

    public static async Task<GraphEventPage> ParseAsync(Stream json, TimeZoneInfo displayZone, CancellationToken cancellationToken = default)
    {
        using var document = await JsonDocument.ParseAsync(json, cancellationToken: cancellationToken).ConfigureAwait(false);
        return Parse(document.RootElement, displayZone);
    }

    public static GraphEventPage Parse(string json, TimeZoneInfo displayZone)
    {
        using var document = JsonDocument.Parse(json);
        return Parse(document.RootElement, displayZone);
    }

    private static GraphEventPage Parse(JsonElement root, TimeZoneInfo displayZone)
    {
        var events = new List<CalendarEvent>();
        if (root.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                var parsed = ParseEvent(item, displayZone);
                if (parsed is not null)
                {
                    events.Add(parsed);
                }
            }
        }

        var nextLink = root.TryGetProperty("@odata.nextLink", out var link) && link.ValueKind == JsonValueKind.String
            ? link.GetString()
            : null;
        return new GraphEventPage(events, nextLink);
    }

    private static CalendarEvent? ParseEvent(JsonElement item, TimeZoneInfo displayZone)
    {
        if (GetBool(item, "isCancelled"))
        {
            return null;
        }

        if (!TryGetDateTime(item, "start", out var startLocal, out var startZone) ||
            !TryGetDateTime(item, "end", out var endLocal, out var endZone))
        {
            return null;
        }

        var title = GetString(item, "subject");
        var type = GetString(item, "type");
        var sensitivity = GetString(item, "sensitivity");
        string? location = null;
        if (item.TryGetProperty("location", out var loc) && loc.ValueKind == JsonValueKind.Object)
        {
            location = GetString(loc, "displayName");
        }

        string? response = null;
        if (item.TryGetProperty("responseStatus", out var rs) && rs.ValueKind == JsonValueKind.Object)
        {
            response = GetString(rs, "response");
        }

        var calendarEvent = new CalendarEvent
        {
            Id = GetString(item, "id") ?? Guid.NewGuid().ToString("N"),
            Title = string.IsNullOrWhiteSpace(title) ? "(No title)" : title.Trim(),
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            ShowAs = ParseShowAs(GetString(item, "showAs")),
            Response = ParseResponse(response),
            IsRecurring = type is "occurrence" or "exception",
            IsOnlineMeeting = GetBool(item, "isOnlineMeeting"),
            IsPrivate = sensitivity is "private" or "confidential",
        };

        if (GetBool(item, "isAllDay"))
        {
            var originalZone = GetString(item, "originalStartTimeZone");
            return calendarEvent with
            {
                IsAllDay = true,
                StartDate = ToAllDayDate(startLocal, startZone, originalZone, displayZone),
                EndDate = ToAllDayDate(endLocal, endZone, originalZone, displayZone),
            };
        }

        return calendarEvent with
        {
            Start = ToInstant(startLocal, startZone, displayZone),
            End = ToInstant(endLocal, endZone, displayZone),
        };
    }

    private static bool TryGetDateTime(JsonElement item, string name, out DateTime value, out string? zone)
    {
        value = default;
        zone = null;
        if (!item.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        zone = GetString(element, "timeZone");
        var text = GetString(element, "dateTime");
        return text is not null &&
            DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out value);
    }

    private static DateTimeOffset ToInstant(DateTime value, string? zoneId, TimeZoneInfo displayZone)
    {
        if (value.Kind == DateTimeKind.Utc || IsUtc(zoneId))
        {
            return new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc));
        }

        if (value.Kind == DateTimeKind.Local)
        {
            return new DateTimeOffset(value);
        }

        return DayRange.LocalToInstant(value, ResolveZone(zoneId) ?? displayZone);
    }

    /// <summary>
    /// All-day events are reported at midnight. If a service converted one to another zone, recover its
    /// date from the event's original zone; otherwise round to the nearest date.
    /// </summary>
    private static DateOnly ToAllDayDate(DateTime value, string? zoneId, string? originalZoneId, TimeZoneInfo displayZone)
    {
        if (value.TimeOfDay == TimeSpan.Zero)
        {
            return DateOnly.FromDateTime(value);
        }

        var originalZone = ResolveZone(originalZoneId);
        if (originalZone is not null)
        {
            var original = TimeZoneInfo.ConvertTime(ToInstant(value, zoneId, displayZone), originalZone).DateTime;
            if (original.TimeOfDay == TimeSpan.Zero)
            {
                return DateOnly.FromDateTime(original);
            }
        }

        return DateOnly.FromDateTime(value.AddHours(12));
    }

    private static bool IsUtc(string? zoneId) =>
        zoneId is not null && (zoneId.Equals("UTC", StringComparison.OrdinalIgnoreCase) ||
            zoneId.Equals("Etc/UTC", StringComparison.OrdinalIgnoreCase) ||
            zoneId.Equals("Coordinated Universal Time", StringComparison.OrdinalIgnoreCase));

    private static TimeZoneInfo? ResolveZone(string? zoneId)
    {
        if (string.IsNullOrWhiteSpace(zoneId))
        {
            return null;
        }

        return ZoneCache.GetOrAdd(zoneId, static id =>
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                return null;
            }
        });
    }

    private static FreeBusyStatus ParseShowAs(string? value) => value switch
    {
        "free" => FreeBusyStatus.Free,
        "tentative" => FreeBusyStatus.Tentative,
        "busy" => FreeBusyStatus.Busy,
        "oof" => FreeBusyStatus.OutOfOffice,
        "workingElsewhere" => FreeBusyStatus.WorkingElsewhere,
        _ => FreeBusyStatus.Unknown,
    };

    private static ResponseStatus ParseResponse(string? value) => value switch
    {
        "organizer" => ResponseStatus.Organizer,
        "accepted" => ResponseStatus.Accepted,
        "tentativelyAccepted" => ResponseStatus.TentativelyAccepted,
        "declined" => ResponseStatus.Declined,
        "notResponded" => ResponseStatus.NotResponded,
        _ => ResponseStatus.None,
    };

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool GetBool(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
