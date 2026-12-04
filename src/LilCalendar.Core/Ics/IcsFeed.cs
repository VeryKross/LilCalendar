using Ical.Net;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using NodaTime;
using NodaTime.TimeZones;
using IcalEvent = Ical.Net.CalendarComponents.CalendarEvent;

namespace LilCalendar.Core.Ics;

/// <summary>
/// Parses an iCalendar feed (such as a calendar published from Outlook) and expands it into the event
/// occurrences that overlap a time range, including recurring series, exceptions and moved occurrences.
/// </summary>
public static class IcsFeed
{
    /// <summary>How far before the range to look for occurrences that started earlier but are still going on.</summary>
    public static readonly TimeSpan LookBack = TimeSpan.FromDays(35);

    private static readonly EvaluationOptions Options = new() { MaxUnmatchedIncrementsLimit = 5000 };
    private static readonly object ResolverLock = new();
    private static TimeZoneInfo fallbackZone = TimeZoneInfo.Local;
    private static bool resolverInstalled;

    /// <summary>
    /// Accepts http(s) and webcal links, which is how calendar apps usually share an iCalendar feed, and
    /// returns the https (or http) address to download.
    /// </summary>
    public static bool TryNormalizeUrl(string? input, out Uri? url)
    {
        url = null;
        var text = input?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (text.StartsWith("webcals://", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text["webcals://".Length..];
        }
        else if (text.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text["webcal://".Length..];
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var parsed)
            || (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp)
            || string.IsNullOrEmpty(parsed.Host))
        {
            return false;
        }

        url = parsed;
        return true;
    }

    public static Calendar Parse(string text)
    {
        var body = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (!body.StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
        {
            throw new CalendarSourceException(
                CalendarErrorKind.ServiceError, "That link didn't return a calendar. Check that you copied the ICS link.");
        }

        try
        {
            return Calendar.Load(body) ?? throw new FormatException("The feed contained no calendar.");
        }
        catch (Exception ex) when (ex is not CalendarSourceException)
        {
            throw new CalendarSourceException(CalendarErrorKind.ServiceError, "The calendar feed couldn't be read.", ex);
        }
    }

    /// <summary>Returns the non-canceled occurrences that overlap [<paramref name="start"/>, <paramref name="end"/>).</summary>
    public static IReadOnlyList<CalendarEvent> Expand(Calendar calendar, DateTimeOffset start, DateTimeOffset end, TimeZoneInfo zone)
    {
        InstallResolver(zone);
        var from = new CalDateTime((start - LookBack).UtcDateTime, "UTC");
        var until = new CalDateTime(end.UtcDateTime.AddDays(1), "UTC");
        var firstDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, zone).DateTime);
        var lastDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(end, zone).DateTime);
        var results = new List<CalendarEvent>();

        foreach (var series in calendar.Events.GroupBy(e => e.Uid ?? string.Empty))
        {
            var overrides = series.Where(e => e.RecurrenceIdentifier is not null).ToList();
            var replaced = new HashSet<DateTimeOffset>(overrides.Select(o => ToInstant(o.RecurrenceIdentifier!.StartTime, zone)));

            foreach (var master in series.Where(e => e.RecurrenceIdentifier is null))
            {
                if (IsCanceled(master))
                {
                    continue;
                }

                List<Occurrence> occurrences;
                try
                {
                    occurrences = master.GetOccurrences(from, Options).TakeWhileBefore(until).ToList();
                }
                catch (Exception)
                {
                    // One unreadable entry shouldn't hide the rest of the calendar.
                    continue;
                }

                var recurring = master.RecurrenceRule is not null || master.RecurrenceDates.GetAllPeriods().Any() || overrides.Count > 0;
                foreach (var occurrence in occurrences)
                {
                    var occurrenceStart = occurrence.Period.StartTime;
                    if (replaced.Contains(ToInstant(occurrenceStart, zone)))
                    {
                        continue;
                    }

                    var occurrenceEnd = occurrence.Period.EffectiveEndTime ?? occurrenceStart;
                    AddIfOverlapping(results, master, occurrenceStart, occurrenceEnd, recurring, start, end, firstDay, lastDay, zone);
                }
            }

            foreach (var item in overrides)
            {
                if (IsCanceled(item) || item.DtStart is not { } itemStart)
                {
                    continue;
                }

                var itemEnd = item.DtEnd
                    ?? (item.Duration is { } duration ? itemStart.Add(duration) : itemStart.HasTime ? itemStart : itemStart.AddDays(1));
                AddIfOverlapping(results, item, itemStart, itemEnd, recurring: true, start, end, firstDay, lastDay, zone);
            }
        }

        return results;
    }

    private static void AddIfOverlapping(
        List<CalendarEvent> results,
        IcalEvent source,
        CalDateTime occurrenceStart,
        CalDateTime occurrenceEnd,
        bool recurring,
        DateTimeOffset start,
        DateTimeOffset end,
        DateOnly firstDay,
        DateOnly lastDay,
        TimeZoneInfo zone)
    {
        CalendarEvent item;
        var id = $"{source.Uid}|{occurrenceStart.Date:yyyyMMdd}{occurrenceStart.Time:HHmmss}";
        if (!occurrenceStart.HasTime || IsOutlookAllDay(source, occurrenceStart, occurrenceEnd))
        {
            var startDate = occurrenceStart.Date;
            var endDate = occurrenceEnd.Date > startDate ? occurrenceEnd.Date : startDate.AddDays(1);
            if (startDate > lastDay || endDate <= firstDay)
            {
                return;
            }

            item = CalendarEvent.CreateAllDay(id, Title(source), startDate, endDate);
        }
        else
        {
            var itemStart = ToInstant(occurrenceStart, zone);
            var itemEnd = occurrenceEnd.HasTime ? ToInstant(occurrenceEnd, zone) : itemStart;
            if (itemEnd < itemStart)
            {
                itemEnd = itemStart;
            }

            var overlaps = itemEnd > itemStart ? itemStart < end && itemEnd > start : itemStart >= start && itemStart < end;
            if (!overlaps)
            {
                return;
            }

            item = CalendarEvent.CreateTimed(id, Title(source), itemStart, itemEnd);
        }

        results.Add(item with
        {
            Location = string.IsNullOrWhiteSpace(source.Location) ? null : source.Location.Trim(),
            ShowAs = ShowAs(source),
            IsRecurring = recurring,
            IsOnlineMeeting = IsOnlineMeeting(source),
            IsPrivate = source.Class is { } classification
                && (classification.Equals("PRIVATE", StringComparison.OrdinalIgnoreCase)
                    || classification.Equals("CONFIDENTIAL", StringComparison.OrdinalIgnoreCase)),
        });
    }

    private static string Title(IcalEvent source) =>
        string.IsNullOrWhiteSpace(source.Summary) ? "(No title)" : source.Summary.Trim();

    private static bool IsCanceled(IcalEvent source) =>
        string.Equals(source.Status, EventStatus.Cancelled, StringComparison.OrdinalIgnoreCase);

    /// <summary>Outlook sometimes writes all-day events as midnight-to-midnight times with an extra flag.</summary>
    private static bool IsOutlookAllDay(IcalEvent source, CalDateTime start, CalDateTime end) =>
        string.Equals(Property(source, "X-MICROSOFT-CDO-ALLDAYEVENT"), "TRUE", StringComparison.OrdinalIgnoreCase)
        && start.Time == TimeOnly.MinValue
        && end.HasTime
        && end.Time == TimeOnly.MinValue;

    private static FreeBusyStatus ShowAs(IcalEvent source)
    {
        var status = Property(source, "X-MICROSOFT-CDO-BUSYSTATUS") ?? Property(source, "X-MICROSOFT-CDO-INTENDEDSTATUS");
        return status?.Trim().ToUpperInvariant() switch
        {
            "FREE" => FreeBusyStatus.Free,
            "TENTATIVE" => FreeBusyStatus.Tentative,
            "BUSY" => FreeBusyStatus.Busy,
            "OOF" => FreeBusyStatus.OutOfOffice,
            "WORKINGELSEWHERE" => FreeBusyStatus.WorkingElsewhere,
            _ => string.Equals(source.Transparency, "TRANSPARENT", StringComparison.OrdinalIgnoreCase)
                ? FreeBusyStatus.Free
                : FreeBusyStatus.Busy,
        };
    }

    private static bool IsOnlineMeeting(IcalEvent source)
    {
        if (Property(source, "X-MICROSOFT-SKYPETEAMSMEETINGURL") is { Length: > 0 }
            || Property(source, "X-MICROSOFT-ONLINEMEETINGCONFLINK") is { Length: > 0 })
        {
            return true;
        }

        return ContainsMeetingLink(source.Location) || ContainsMeetingLink(source.Description);
    }

    private static bool ContainsMeetingLink(string? text) =>
        text is not null
        && (text.Contains("teams.microsoft.com/l/meetup-join", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Microsoft Teams Meeting", StringComparison.OrdinalIgnoreCase)
            || text.Contains("zoom.us/j/", StringComparison.OrdinalIgnoreCase)
            || text.Contains("meet.google.com/", StringComparison.OrdinalIgnoreCase));

    private static string? Property(IcalEvent source, string name) =>
        source.Properties.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))?.Value?.ToString();

    /// <summary>Times without a time zone ("floating") are read in the user's own time zone.</summary>
    private static DateTimeOffset ToInstant(CalDateTime value, TimeZoneInfo zone)
    {
        if (!value.HasTime)
        {
            return DayRange.LocalToInstant(value.Date.ToDateTime(TimeOnly.MinValue), zone);
        }

        return value.IsFloating
            ? DayRange.LocalToInstant(value.Value, zone)
            : new DateTimeOffset(DateTime.SpecifyKind(value.AsUtc, DateTimeKind.Utc));
    }

    /// <summary>
    /// Outlook names time zones with Windows IDs and sometimes with custom names. Resolve what the system
    /// knows and fall back to the user's own zone rather than failing the whole feed.
    /// </summary>
    private static void InstallResolver(TimeZoneInfo zone)
    {
        lock (ResolverLock)
        {
            fallbackZone = zone;
            if (resolverInstalled)
            {
                return;
            }

            var builtIn = TimeZoneResolvers.Default;
            TimeZoneResolvers.TimeZoneResolver = id => Resolve(builtIn, id);
            resolverInstalled = true;
        }
    }

    private static DateTimeZone Resolve(Func<string, DateTimeZone> builtIn, string id)
    {
        var trimmed = id.Trim().Trim('"');
        if (trimmed.Equals("tzone://Microsoft/Utc", StringComparison.OrdinalIgnoreCase))
        {
            return DateTimeZone.Utc;
        }

        try
        {
            if (builtIn(trimmed) is { } zone)
            {
                return zone;
            }
        }
        catch (Exception)
        {
        }

        try
        {
            return BclDateTimeZone.FromTimeZoneInfo(TimeZoneInfo.FindSystemTimeZoneById(trimmed));
        }
        catch (Exception)
        {
            return BclDateTimeZone.FromTimeZoneInfo(fallbackZone);
        }
    }
}
