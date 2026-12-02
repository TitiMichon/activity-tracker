using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    /// <summary>The activities, without the trackers: the Heatmap view is for activities only (#100).</summary>
    public IReadOnlyList<Activity> PlannedActivities => Activities.Where(a => !a.IsTracker).ToList();

    /// <summary>The entries of the activities, without those of the trackers (they have their own stats in the Track tab).</summary>
    public IEnumerable<Entry> ActivityEntries()
    {
        var trackers = Activities.Where(a => a.IsTracker).Select(a => a.Id).ToHashSet();
        return Entries.Where(e => !trackers.Contains(e.ActivityId));
    }

    /// <summary>This week, this month and the lifetime of a tracker, up to today.</summary>
    public IReadOnlyList<TrackerPeriodStats> TrackerStatsOf(Activity tracker) =>
        TrackerStats.All(tracker, EntriesFor(tracker.Id), Today, FirstDayOfWeek);

    /// <summary>The most common levels of a scale over a period up to today (#112).</summary>
    public IReadOnlyList<PodiumPlace> TrackerPodium(Activity tracker, StatsPeriod period) =>
        TrackerStats.Podium(tracker, EntriesFor(tracker.Id), period, Today, FirstDayOfWeek);

    /// <summary>The stats card of an activity (#119): times per week, month and lifetime, streaks and objective.</summary>
    public ActivityStats ActivityStatsOf(Activity activity) => ActivityStats.Of(activity, EntriesFor(activity.Id), Today, FirstDayOfWeek);
}
