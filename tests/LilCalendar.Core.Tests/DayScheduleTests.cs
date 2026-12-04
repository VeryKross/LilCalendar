using LilCalendar.Core;

namespace LilCalendar.Core.Tests;

public class DayScheduleTests
{
    private static readonly DateOnly Day = new(2025, 12, 4);

    private static CalendarEvent Timed(string title, int startHour, int startMinute, int minutes) =>
        CalendarEvent.CreateTimed(
            title,
            title,
            Zones.At(Zones.Pacific, 2025, 12, 4, startHour, startMinute),
            Zones.At(Zones.Pacific, 2025, 12, 4, startHour, startMinute).AddMinutes(minutes));

    private static PositionedEvent Find(DaySchedule schedule, string title) =>
        schedule.TimedEvents.Single(p => p.Event.Title == title);

    [Fact]
    public void HourMarksSkipAndRepeatWallClockHoursOnTransitionDays()
    {
        var spring = DaySchedule.Build(new DateOnly(2025, 3, 9), Zones.Pacific, []);
        var fall = DaySchedule.Build(new DateOnly(2025, 11, 2), Zones.Pacific, []);

        Assert.Equal(23, spring.HourMarks.Count);
        Assert.Equal([0, 1, 3], spring.HourMarks.Take(3).Select(m => m.WallClock.Hour));
        Assert.Equal(25, fall.HourMarks.Count);
        Assert.Equal([0, 1, 1, 2], fall.HourMarks.Take(4).Select(m => m.WallClock.Hour));
        Assert.Equal(120, fall.HourMarks[2].Minute);
    }

    [Fact]
    public void OverlapsShareAClusterAndReuseFreedColumns()
    {
        var schedule = DaySchedule.Build(Day, Zones.Pacific,
        [
            Timed("A", 9, 0, 60),
            Timed("B", 9, 30, 60),
            Timed("C", 10, 15, 45),
            Timed("D", 13, 0, 30),
        ]);

        Assert.Equal((0, 2), (Find(schedule, "A").Column, Find(schedule, "A").ColumnCount));
        Assert.Equal((1, 2), (Find(schedule, "B").Column, Find(schedule, "B").ColumnCount));
        Assert.Equal((0, 2), (Find(schedule, "C").Column, Find(schedule, "C").ColumnCount));
        Assert.Equal((0, 1), (Find(schedule, "D").Column, Find(schedule, "D").ColumnCount));
    }

    [Fact]
    public void BackToBackEventsDoNotOverlap()
    {
        var schedule = DaySchedule.Build(Day, Zones.Pacific, [Timed("A", 9, 0, 60), Timed("B", 10, 0, 60)]);

        Assert.All(schedule.TimedEvents, p => Assert.Equal(1, p.ColumnCount));
    }

    [Fact]
    public void ZeroLengthEventIsShownAndReservesMinimumHeight()
    {
        var schedule = DaySchedule.Build(Day, Zones.Pacific, [Timed("Reminder", 9, 0, 0), Timed("Next", 9, 5, 30)]);

        var reminder = Find(schedule, "Reminder");
        Assert.Equal(540, reminder.StartMinute);
        Assert.Equal(540, reminder.EndMinute);
        Assert.Equal(2, reminder.ColumnCount);
    }

    [Fact]
    public void OvernightEventIsClippedToEachDay()
    {
        var overnight = CalendarEvent.CreateTimed(
            "deploy", "Deploy", Zones.At(Zones.Pacific, 2025, 12, 4, 23, 30), Zones.At(Zones.Pacific, 2025, 12, 5, 0, 30));

        var today = Find(DaySchedule.Build(Day, Zones.Pacific, [overnight]), "Deploy");
        var tomorrow = Find(DaySchedule.Build(Day.AddDays(1), Zones.Pacific, [overnight]), "Deploy");

        Assert.Equal((1410d, 1440d), (today.StartMinute, today.EndMinute));
        Assert.Equal((0d, 30d), (tomorrow.StartMinute, tomorrow.EndMinute));
    }

    [Fact]
    public void AllDayEndDateIsExclusive()
    {
        var events = new[] { CalendarEvent.CreateAllDay("trip", "Trip", Day, Day.AddDays(2)) };

        Assert.Single(DaySchedule.Build(Day, Zones.Pacific, events).AllDayEvents);
        Assert.Single(DaySchedule.Build(Day.AddDays(1), Zones.Pacific, events).AllDayEvents);
        Assert.True(DaySchedule.Build(Day.AddDays(2), Zones.Pacific, events).IsEmpty);
    }

    [Fact]
    public void TimedEventsSpanningWholeDaysMoveToAllDayBand()
    {
        var conference = CalendarEvent.CreateTimed(
            "conf", "Conference", Zones.At(Zones.Pacific, 2025, 12, 3, 9), Zones.At(Zones.Pacific, 2025, 12, 5, 17));

        var schedule = DaySchedule.Build(Day, Zones.Pacific, [conference]);

        Assert.Single(schedule.AllDayEvents);
        Assert.Empty(schedule.TimedEvents);
    }
}
