using LilCalendar.Core;

namespace LilCalendar.Core.Tests;

public class DayRangeTests
{
    [Theory]
    [InlineData(2025, 3, 9, 23)]
    [InlineData(2025, 11, 2, 25)]
    [InlineData(2025, 12, 4, 24)]
    public void DayLengthFollowsDaylightSavingTransitions(int year, int month, int day, int hours)
    {
        var range = DayRange.For(new DateOnly(year, month, day), Zones.Pacific);

        Assert.Equal(TimeSpan.FromHours(hours), range.Length);
    }

    [Fact]
    public void MissingMidnightStartsAtFirstValidTime()
    {
        var range = DayRange.For(new DateOnly(2025, 9, 8), Zones.MidnightGap);

        Assert.Equal(new DateTimeOffset(2025, 9, 8, 1, 0, 0, TimeSpan.FromHours(-3)), range.Start);
        Assert.Equal(TimeSpan.FromHours(23), range.Length);
        Assert.Equal(range.Start, DayRange.For(new DateOnly(2025, 9, 7), Zones.MidnightGap).End);
    }

    [Fact]
    public void RepeatedTimeUsesFirstOccurrence()
    {
        var instant = DayRange.LocalToInstant(new DateTime(2025, 11, 2, 1, 30, 0), Zones.Pacific);

        Assert.Equal(TimeSpan.FromHours(-7), instant.Offset);
    }
}
