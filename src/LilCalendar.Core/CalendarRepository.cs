using System.Collections.Concurrent;
using LilCalendar.Core.Caching;

namespace LilCalendar.Core;

/// <summary>
/// Serves days from memory, then the protected disk snapshot, and refreshes them from a calendar source.
/// One repository instance belongs to one calendar.
/// </summary>
public sealed class CalendarRepository(ICalendarSource source, SnapshotStore? store, string calendarKey, TimeProvider timeProvider)
{
    /// <summary>All-day events are stored relative to the zone they were created in, so query a little wider and filter locally.</summary>
    private static readonly TimeSpan QueryMargin = TimeSpan.FromHours(14);

    private readonly ConcurrentDictionary<DateOnly, DaySnapshot> memory = new();

    public string CalendarKey { get; } = calendarKey;

    public TimeZoneInfo Zone => timeProvider.LocalTimeZone;

    public DaySnapshot? GetCached(DateOnly date)
    {
        var zoneId = Zone.Id;
        if (memory.TryGetValue(date, out var cached) && cached.ZoneId == zoneId)
        {
            return cached;
        }

        var loaded = store?.Load(CalendarKey, date);
        if (loaded is null || loaded.ZoneId != zoneId)
        {
            return null;
        }

        memory[date] = loaded;
        return loaded;
    }

    public async Task<DaySnapshot> RefreshAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var snapshots = await LoadRangeAsync(date, date, cancellationToken).ConfigureAwait(false);
        return snapshots[0];
    }

    /// <summary>Loads several days with one request and stores a snapshot for each.</summary>
    public Task<IReadOnlyList<DaySnapshot>> PrefetchAsync(DateOnly first, DateOnly last, CancellationToken cancellationToken) =>
        LoadRangeAsync(first, last, cancellationToken);

    public void PurgeOutside(DateOnly keepFrom, DateOnly keepTo)
    {
        foreach (var date in memory.Keys.Where(d => d < keepFrom || d > keepTo))
        {
            memory.TryRemove(date, out _);
        }

        store?.Purge(CalendarKey, keepFrom, keepTo);
    }

    public void ForgetMemory() => memory.Clear();

    private async Task<IReadOnlyList<DaySnapshot>> LoadRangeAsync(DateOnly first, DateOnly last, CancellationToken cancellationToken)
    {
        if (last < first)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        var zone = Zone;
        var firstDay = DayRange.For(first, zone);
        var lastDay = DayRange.For(last, zone);
        var events = await source
            .GetEventsAsync(firstDay.Start - QueryMargin, lastDay.End + QueryMargin, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        var fetchedAt = timeProvider.GetUtcNow();
        var snapshots = new List<DaySnapshot>();
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            var day = DayRange.For(date, zone);
            var snapshot = new DaySnapshot(date, zone.Id, fetchedAt, events.Where(e => DaySchedule.OccursOn(e, day)).ToList());
            memory[date] = snapshot;
            store?.Save(CalendarKey, snapshot);
            snapshots.Add(snapshot);
        }

        return snapshots;
    }
}
