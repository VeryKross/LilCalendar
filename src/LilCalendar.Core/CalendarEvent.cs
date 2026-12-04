namespace LilCalendar.Core;

public enum FreeBusyStatus
{
    Unknown,
    Free,
    Tentative,
    Busy,
    OutOfOffice,
    WorkingElsewhere,
}

public enum ResponseStatus
{
    None,
    Organizer,
    Accepted,
    TentativelyAccepted,
    Declined,
    NotResponded,
}

/// <summary>
/// One occurrence of a calendar entry. Timed events use <see cref="Start"/> and <see cref="End"/>;
/// all-day events use <see cref="StartDate"/> and the exclusive <see cref="EndDate"/>.
/// </summary>
public sealed record CalendarEvent
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public string? Location { get; init; }

    public bool IsAllDay { get; init; }

    public DateTimeOffset Start { get; init; }

    public DateTimeOffset End { get; init; }

    public DateOnly StartDate { get; init; }

    public DateOnly EndDate { get; init; }

    public FreeBusyStatus ShowAs { get; init; } = FreeBusyStatus.Busy;

    public ResponseStatus Response { get; init; }

    public bool IsRecurring { get; init; }

    public bool IsOnlineMeeting { get; init; }

    public bool IsPrivate { get; init; }

    public static CalendarEvent CreateTimed(string id, string title, DateTimeOffset start, DateTimeOffset end) =>
        new() { Id = id, Title = title, Start = start, End = end };

    public static CalendarEvent CreateAllDay(string id, string title, DateOnly startDate, DateOnly endDateExclusive) =>
        new() { Id = id, Title = title, IsAllDay = true, StartDate = startDate, EndDate = endDateExclusive };
}
