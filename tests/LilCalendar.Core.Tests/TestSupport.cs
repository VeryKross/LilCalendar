using LilCalendar.Core;

namespace LilCalendar.Core.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset now, TimeZoneInfo zone) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();

    public override TimeZoneInfo LocalTimeZone => zone;
}

internal static class Zones
{
    public static readonly TimeZoneInfo Pacific = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");

    /// <summary>A zone whose daylight-saving time starts at midnight, so that midnight doesn't exist on Sept. 8.</summary>
    public static readonly TimeZoneInfo MidnightGap = TimeZoneInfo.CreateCustomTimeZone(
        "Test/MidnightGap",
        TimeSpan.FromHours(-4),
        "Midnight gap",
        "Gap standard",
        "Gap daylight",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 9, 8),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 4, 6)),
        ]);

    public static DateTimeOffset At(TimeZoneInfo zone, int year, int month, int day, int hour, int minute = 0) =>
        DayRange.LocalToInstant(new DateTime(year, month, day, hour, minute, 0), zone);
}
