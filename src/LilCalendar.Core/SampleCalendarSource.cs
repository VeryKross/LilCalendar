namespace LilCalendar.Core;

/// <summary>
/// A deterministic, made-up calendar used for demos, screenshots, and testing without an account.
/// </summary>
public sealed class SampleCalendarSource(TimeProvider timeProvider, TimeSpan delay = default, CalendarErrorKind? failWith = null)
    : ICalendarSource
{
    public async Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, timeProvider, cancellationToken).ConfigureAwait(false);
        }

        if (failWith is { } kind)
        {
            throw new CalendarSourceException(kind, kind switch
            {
                CalendarErrorKind.Offline => "Couldn't reach Microsoft 365.",
                CalendarErrorKind.SignInRequired => "Sign-in is required.",
                CalendarErrorKind.AccessDenied => "Access to the calendar was denied.",
                CalendarErrorKind.Throttled => "Microsoft 365 is busy. Try again shortly.",
                _ => "Microsoft 365 returned an error (500).",
            });
        }

        var zone = timeProvider.LocalTimeZone;
        var first = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, zone).DateTime);
        var last = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(end, zone).DateTime);
        var events = new Dictionary<string, CalendarEvent>();
        for (var date = first.AddDays(-1); date <= last; date = date.AddDays(1))
        {
            foreach (var e in EventsFor(date, zone))
            {
                var overlaps = e.IsAllDay
                    ? e.StartDate <= last && e.EndDate > first
                    : e.Start < end && e.End > start;
                if (overlaps)
                {
                    events.TryAdd(e.Id, e);
                }
            }
        }

        return events.Values.ToList();
    }

    public static IEnumerable<CalendarEvent> EventsFor(DateOnly date, TimeZoneInfo zone)
    {
        var n = 0;
        string NextId() => $"sample-{date:yyyyMMdd}-{n++}";
        CalendarEvent At(int hour, int minute, int minutes, string title) =>
            CalendarEvent.CreateTimed(
                NextId(),
                title,
                DayRange.LocalToInstant(date.ToDateTime(new TimeOnly(hour, minute)), zone),
                DayRange.LocalToInstant(date.ToDateTime(new TimeOnly(hour, minute)).AddMinutes(minutes), zone));

        switch (date.DayOfWeek)
        {
            case DayOfWeek.Sunday:
                yield break;

            case DayOfWeek.Saturday:
                yield return At(10, 0, 90, "Farmers market") with { Location = "Downtown plaza", ShowAs = FreeBusyStatus.Free };
                yield break;
        }

        var monday = date.AddDays(-((int)date.DayOfWeek - (int)DayOfWeek.Monday));
        yield return CalendarEvent.CreateAllDay($"sample-sprint-{monday:yyyyMMdd}", "Sprint review week", monday, monday.AddDays(5)) with
        {
            ShowAs = FreeBusyStatus.Free,
        };

        yield return CalendarEvent.CreateAllDay(NextId(), "Alex out of office", date, date.AddDays(1)) with { ShowAs = FreeBusyStatus.Free };
        yield return CalendarEvent.CreateAllDay(NextId(), "Release freeze", date, date.AddDays(1)) with { ShowAs = FreeBusyStatus.Free };

        yield return At(9, 0, 15, "Daily standup") with { IsRecurring = true, IsOnlineMeeting = true, Response = ResponseStatus.Accepted };
        yield return At(10, 0, 60, "Design review: day view") with
        {
            Location = "Conference Room 4",
            ShowAs = FreeBusyStatus.Tentative,
            Response = ResponseStatus.TentativelyAccepted,
        };
        yield return At(12, 0, 60, "Lunch & learn: Windows tips") with { IsOnlineMeeting = true, Response = ResponseStatus.Accepted };
        yield return At(13, 0, 60, "1:1 with Jordan") with { IsRecurring = true, IsOnlineMeeting = true, Response = ResponseStatus.Organizer };
        yield return At(13, 30, 60, "Customer sync") with { Location = "Microsoft Teams Meeting", IsOnlineMeeting = true, Response = ResponseStatus.Accepted };
        yield return At(15, 0, 90, "Focus time") with { ShowAs = FreeBusyStatus.Free, Response = ResponseStatus.Organizer };
        yield return At(16, 0, 30, "Build triage") with { IsRecurring = true, IsOnlineMeeting = true, Response = ResponseStatus.Accepted };
        yield return At(17, 0, 15, "Daily time entry") with { IsRecurring = true, Response = ResponseStatus.Organizer, IsPrivate = true };

        if (date.DayOfWeek == DayOfWeek.Wednesday)
        {
            yield return At(23, 30, 60, "Deployment window") with { Location = "Ops bridge", IsOnlineMeeting = true };
        }
    }
}
