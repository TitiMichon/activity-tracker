using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>Today's value of a tracker: the level picked (scale) or the count / total logged (others).</summary>
/// <param name="Level">The scale option logged today, null if none.</param>
/// <param name="Total">Number of check-ins, or sum of the values, logged today.</param>
/// <param name="Target">Daily objective, if the tracker has one.</param>
/// <param name="IsLimit">The daily objective is a limit ("at most 5 cigarettes"), not a target to reach.</param>
public sealed record TrackerValue(ActivityOption? Level, double Total, double? Target, bool IsLimit = false)
{
    public bool IsEmpty => Level is null && Total == 0;

    /// <summary>Today's total went over the daily limit.</summary>
    public bool IsOver => IsLimit && Target is { } limit && Total > limit;
}

public sealed partial class TrackerService
{
    /// <summary>Active trackers, in the user's order.</summary>
    public IReadOnlyList<Activity> Trackers() => ActiveActivities.Where(a => a.IsTracker).OrderBy(a => a.SortOrder).ToList();

    /// <summary>
    /// Every tracker, for the Track tab: the active ones in the user's order, then the inactive ones.
    /// A tracker is inactive when <see cref="Activity.Archived"/> is set: it leaves Today but keeps its entries.
    /// </summary>
    public IReadOnlyList<Activity> AllTrackers() =>
        Activities.Where(a => a.IsTracker).OrderBy(a => a.Archived).ThenBy(a => a.SortOrder).ToList();

    /// <summary>Turns a tracker on (back on Today) or off (inactive: off Today, faded at the end of the Track tab).</summary>
    public Task SetTrackerActiveAsync(Guid id, bool active) => SetArchivedAsync(id, !active);

    public TrackerValue TrackerValueOn(Activity tracker, DateOnly date)
    {
        var entries = EntriesOn(date, tracker.Id).ToList();
        var daily = tracker.Goal is { Period: GoalPeriod.Day } goal ? goal : null;
        var target = daily?.Target;
        var isLimit = daily?.IsLimit == true;
        return tracker.Kind switch
        {
            ActivityKind.Scale => new(tracker.FindOption(entries.LastOrDefault()?.OptionId), 0, null),
            ActivityKind.Quantity => new(null, entries.Sum(e => e.Value ?? 0), target, isLimit),
            _ => new(null, entries.Count, target, isLimit),
        };
    }

    /// <summary>
    /// One step up (+1) or down (-1) for today. A scale moves to the next / previous level, keeping a single entry for the
    /// day; below the first level the day is cleared, and above the last one it is cleared too when
    /// <paramref name="wrap"/> (a tap cycles), otherwise it stays on the last level. Other trackers log one more
    /// (the default value for quantities) or remove the last entry of the day.
    /// </summary>
    public async Task StepTrackerAsync(Guid id, int direction, bool wrap = false)
    {
        var tracker = GetActivity(id) ?? throw new KeyNotFoundException($"Activity {id} not found.");
        var today = EntriesOn(Today, id).ToList();

        if (tracker.Kind != ActivityKind.Scale)
        {
            if (direction > 0)
            {
                await LogAsync(id, tracker.Kind == ActivityKind.Quantity ? tracker.DefaultValue ?? 1 : null);
            }
            else if (today.Count > 0)
            {
                await DeleteEntryAsync(today[^1].Id);
            }

            return;
        }

        if (tracker.Options.Count == 0)
        {
            return;
        }

        var last = today.LastOrDefault();
        var current = last is null ? -1 : tracker.Options.FindIndex(o => o.Id == last.OptionId);
        var next = current + Math.Sign(direction);
        if (next >= tracker.Options.Count)
        {
            if (!wrap)
            {
                return;
            }

            next = -1;
        }

        if (next < 0)
        {
            if (today.Count > 0)
            {
                _data.Entries.RemoveAll(e => e.ActivityId == id && e.Date == Today);
                await PersistAsync();
            }

            return;
        }

        if (last is null)
        {
            await LogAsync(id, optionId: tracker.Options[next].Id);
            return;
        }

        foreach (var extra in today.SkipLast(1))
        {
            _data.Entries.Remove(extra); // one level per day
        }

        last.OptionId = tracker.Options[next].Id;
        last.Timestamp = Now;
        await PersistAsync();
    }
}
