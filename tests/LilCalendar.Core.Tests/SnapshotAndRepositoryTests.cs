using LilCalendar.Core;
using LilCalendar.Core.Caching;

namespace LilCalendar.Core.Tests;

public sealed class SnapshotAndRepositoryTests : IDisposable
{
    private static readonly DateOnly Thursday = new(2025, 12, 4);
    private readonly string root = Path.Combine(Path.GetTempPath(), "LilCalendarTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private SnapshotStore CreateStore() => new(root, bytes => bytes, bytes => bytes);

    private static DaySnapshot Snapshot(DateOnly date) => new(
        date,
        Zones.Pacific.Id,
        DateTimeOffset.UnixEpoch,
        [CalendarEvent.CreateTimed("1", "Standup", Zones.At(Zones.Pacific, 2025, 12, 4, 9), Zones.At(Zones.Pacific, 2025, 12, 4, 10)) with
        {
            ShowAs = FreeBusyStatus.Tentative,
            IsRecurring = true,
        }]);

    private sealed class CountingSource(ICalendarSource inner) : ICalendarSource
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
        {
            Calls++;
            return inner.GetEventsAsync(start, end, cancellationToken);
        }
    }

    [Fact]
    public void SnapshotRoundTripsAndCorruptionIsAMiss()
    {
        var store = CreateStore();
        Assert.True(store.Save("abc", Snapshot(Thursday)));

        var loaded = store.Load("abc", Thursday);
        Assert.NotNull(loaded);
        Assert.Equal(Snapshot(Thursday).Events, loaded.Events);

        File.WriteAllText(Path.Combine(root, "abc", "2025-12-04.bin"), "{ not json");
        Assert.Null(store.Load("abc", Thursday));
    }

    [Fact]
    public void PurgeKeepsOnlyTheRetainedWindowAndClearRemovesCalendar()
    {
        var store = CreateStore();
        foreach (var offset in new[] { -10, 0, 3, 20 })
        {
            store.Save("abc", Snapshot(Thursday.AddDays(offset)));
        }

        store.Purge("abc", Thursday.AddDays(-7), Thursday.AddDays(14));

        Assert.Equal(
            ["2025-12-04.bin", "2025-12-07.bin"],
            Directory.GetFiles(Path.Combine(root, "abc")).Select(Path.GetFileName).Order());

        store.Clear("abc");
        Assert.False(Directory.Exists(Path.Combine(root, "abc")));
    }

    [Fact]
    public void CalendarKeysCannotEscapeTheCacheFolder()
    {
        Assert.Throws<ArgumentException>(() => CreateStore().Load(@"..\other", Thursday));
        Assert.Matches("^[0-9a-f]{16}$", SnapshotStore.CalendarKeyFor("ics:https://outlook.office365.com/owa/calendar/abc/def/calendar.ics"));
    }

    [Fact]
    public async Task PrefetchMakesOneRequestAndCachesEachDay()
    {
        var time = new FixedTimeProvider(Zones.At(Zones.Pacific, 2025, 12, 4, 8), Zones.Pacific);
        var source = new CountingSource(new SampleCalendarSource(time));
        var repository = new CalendarRepository(source, CreateStore(), "sample", time);

        var days = await repository.PrefetchAsync(Thursday.AddDays(-3), Thursday.AddDays(3), CancellationToken.None);

        Assert.Equal(1, source.Calls);
        Assert.Equal(7, days.Count);
        var thursday = days.Single(d => d.Date == Thursday);
        Assert.Contains(thursday.Events, e => e.Title == "Deployment window");
        Assert.Empty(days.Single(d => d.Date == new DateOnly(2025, 12, 7)).Events);

        var reopened = new CalendarRepository(source, CreateStore(), "sample", time);
        Assert.Equal(thursday.Events.Count, reopened.GetCached(Thursday)?.Events.Count);
        Assert.Equal(1, source.Calls);

        var otherZone = new CalendarRepository(source, CreateStore(), "sample", new FixedTimeProvider(time.Now, TimeZoneInfo.Utc));
        Assert.Null(otherZone.GetCached(Thursday));
    }
}
