namespace LilCalendar.Core;

/// <summary>
/// The instants that bound one local calendar date: local midnight up to the next local midnight.
/// The length is 23 or 25 hours on daylight-saving transition days.
/// </summary>
public readonly record struct DayRange(DateOnly Date, DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Length => End - Start;

    public static DayRange For(DateOnly date, TimeZoneInfo zone) =>
        new(date, StartOfDay(date, zone), StartOfDay(date.AddDays(1), zone));

    public static DateOnly Today(TimeZoneInfo zone, DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

    public static DateTimeOffset StartOfDay(DateOnly date, TimeZoneInfo zone) =>
        LocalToInstant(date.ToDateTime(TimeOnly.MinValue), zone);

    /// <summary>
    /// Converts a wall-clock time in <paramref name="zone"/> to an instant. A time skipped by a
    /// daylight-saving gap moves to the first valid time after it; a repeated time uses its first occurrence.
    /// </summary>
    public static DateTimeOffset LocalToInstant(DateTime wallClock, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified);
        for (var guard = 0; zone.IsInvalidTime(local) && guard < 16; guard++)
        {
            local = local.AddMinutes(15);
        }

        if (zone.IsAmbiguousTime(local))
        {
            return new DateTimeOffset(local, zone.GetAmbiguousTimeOffsets(local).Max());
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
