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

    /// <summary>A tracker's stats from <paramref name="from"/> to <paramref name="to"/>, up to today (#131).</summary>
    public TrackerPeriodStats TrackerStatsIn(Activity tracker, DateOnly from, DateOnly to) =>
        TrackerStats.For(tracker, EntriesFor(tracker.Id), from, to, Today);

    /// <summary>The most common levels of a scale from <paramref name="from"/> to <paramref name="to"/>, up to today (#112, #131).</summary>
    public IReadOnlyList<PodiumPlace> TrackerPodium(Activity tracker, DateOnly from, DateOnly to) =>
        TrackerStats.Podium(tracker, EntriesFor(tracker.Id), from, to, Today);

    /// <summary>The stats card of an activity (#119): times per week, month and lifetime, streaks and objective.</summary>
    public ActivityStats ActivityStatsOf(Activity activity) => ActivityStats.Of(activity, EntriesFor(activity.Id), Today, FirstDayOfWeek);
}
