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

    /// <summary>The days of an activity in the week containing <paramref name="date"/>, for the Activities tab's week view (#119).</summary>
    public IReadOnlyList<ActivityDay> ActivityWeekDays(Activity activity, DateOnly date) =>
        ActivityWeek.Days(activity, EntriesFor(activity.Id), date, Today, FirstDayOfWeek);

    /// <summary>Done today, or the next planned day: the status of an activity's block in the Activities list (#119).</summary>
    public ActivityStatus ActivityStatusOf(Activity activity) => ActivityWeek.Status(activity, EntriesFor(activity.Id), Today);
}
