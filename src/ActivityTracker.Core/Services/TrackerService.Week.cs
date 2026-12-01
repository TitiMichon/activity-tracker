using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    /// <summary>The days of a tracker in the week containing <paramref name="date"/>, for the Track tab's week view (#99).</summary>
    public IReadOnlyList<TrackerDay> TrackerWeekDays(Activity tracker, DateOnly date)
    {
        var entries = EntriesFor(tracker.Id).ToList();
        return TrackerWeek.Days(date, FirstDayOfWeek)
            .Select(d => TrackerWeek.Day(tracker, TrackerValueOn(tracker, d), entries, d, Today, FirstDayOfWeek))
            .ToList();
    }
}
