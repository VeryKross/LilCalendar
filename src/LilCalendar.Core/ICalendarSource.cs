namespace LilCalendar.Core;

public interface ICalendarSource
{
    /// <summary>
    /// Returns every non-canceled event occurrence that overlaps the range, including occurrences of
    /// recurring series and all-day events covering any date in the range.
    /// </summary>
    Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken);
}

public enum CalendarErrorKind
{
    Offline,
    SignInRequired,
    AccessDenied,
    Throttled,
    ServiceError,
}

public sealed class CalendarSourceException(CalendarErrorKind kind, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public CalendarErrorKind Kind { get; } = kind;
}
