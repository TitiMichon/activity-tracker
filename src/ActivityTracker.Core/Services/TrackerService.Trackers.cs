using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>Today's value of a tracker: the level picked (scale) or the count / total logged (others).</summary>
/// <param name="Level">The scale option logged today, null if none.</param>
/// <param name="Total">Number of check-ins, or sum of the values, logged today.</param>
/// <param name="Goal">Amount to reach in the day (<see cref="Activity.DailyGoal"/>, or an "at least" objective per day).</param>
/// <param name="Limit">Amount not to reach in the day (<see cref="Activity.DailyLimit"/>, or an "at most" objective per day).</param>
/// <param name="Stretch">A second, higher goal of the day (<see cref="Activity.DailyStretchGoal"/>, #193).</param>
public sealed record TrackerValue(ActivityOption? Level, double Total, double? Goal = null, double? Limit = null, double? Stretch = null)
{
    /// <summary>The second goal of the day is reached too (#193): the tracker shows a star.</summary>
    public bool StretchReached => Stretch is { } stretch && Total >= stretch;

    public bool IsEmpty => Level is null && Total == 0;

    /// <summary>The daily goal is reached: the tracker shows a check.</summary>
    public bool GoalReached => Goal is { } goal && Total >= goal;

    /// <summary>The daily limit is reached: the tracker shows a cross.</summary>
    public bool LimitReached => Limit is { } limit && Total >= limit;

    /// <summary>Today's total went over the daily limit.</summary>
    public bool IsOver => Limit is { } limit && Total > limit;
}

public sealed partial class TrackerService
{
    /// <summary>Active trackers, in the user's order.</summary>
    public IReadOnlyList<Activity> Trackers() => ActiveActivities.Where(a => a.IsTracker).OrderBy(a => a.SortOrder).ToList();

    /// <summary>The trackers of Today's row on <paramref name="date"/>: a scheduled Check tracker only on its days (#155).</summary>
    public IReadOnlyList<Activity> TrackersOn(DateOnly date) =>
        Trackers().Where(t => TrackerSchedule.IsShown(t, date, _data.Entries)).ToList();

    /// <summary>A scheduled tracker is due on <paramref name="date"/> and not done yet: Today marks its circle.</summary>
    public bool TrackerDueOn(Activity tracker, DateOnly date) =>
        TrackerSchedule.IsScheduled(tracker) && TrackerSchedule.IsDue(tracker, date, _data.Entries)
        && EntriesOn(date, tracker.Id).Count() < TrackerSchedule.Required(tracker);

    /// <summary>
    /// Every tracker, for the Track tab: the active ones in the user's order, then the inactive ones.
    /// A tracker is inactive when <see cref="Activity.Archived"/> is set: it leaves Today but keeps its entries.
    /// </summary>
    public IReadOnlyList<Activity> AllTrackers() =>
        Activities.Where(a => a.IsTracker).OrderBy(a => a.Archived).ThenBy(a => a.SortOrder).ToList();

    /// <summary>
    /// The active tracker that tints the calendar days' background with its value of the day (#101), if any.
    /// See <see cref="Activity.CalendarBackground"/>.
    /// </summary>
    public Activity? CalendarBackgroundTracker() =>
        Trackers().FirstOrDefault(a => a.CalendarBackground);

    /// <summary>
    /// How the background tracker tints a calendar day: its <see cref="CalendarTrackers.Mark"/> of that day, or null when
    /// no tracker has the option or nothing is logged that day.
    /// </summary>
    public CalendarMark? CalendarTintOn(DateOnly date) =>
        CalendarBackgroundTracker() is { } tracker ? CalendarTrackers.Mark(tracker, TrackerValueOn(tracker, date)) : null;

    /// <summary>
    /// Moves an active tracker to the position <paramref name="to"/> among the active trackers (drag and drop in the Track
    /// tab, #111). The new order shows on Today too.
    /// </summary>
    public Task MoveTrackerAsync(Guid id, int to) => ReorderAsync(id, to, a => a.IsTracker && !a.Archived);

    /// <summary>
    /// Moves an active activity to the position <paramref name="to"/> among the active activities (drag and drop in the
    /// Activities tab's list, #119; without groups since #124). The new order shows wherever activities are listed.
    /// </summary>
    public Task MoveActivityToAsync(Guid id, int to) => ReorderAsync(id, to, a => !a.IsTracker && !a.Archived);

    /// <summary>Saves the order once <paramref name="id"/> moves to <paramref name="to"/> among the <paramref name="movable"/> activities.</summary>
    private async Task ReorderAsync(Guid id, int to, Func<Activity, bool> movable)
    {
        var ordered = Activities;
        var reordered = TrackerOrder.Reorder(ordered, id, to, movable);
        if (reordered.SequenceEqual(ordered))
        {
            return; // dropped where it was
        }

        for (var i = 0; i < reordered.Count; i++)
        {
            reordered[i].SortOrder = i;
        }

        await PersistAsync();
    }

    /// <summary>Turns a tracker on (back on Today) or off (inactive: off Today, faded at the end of the Track tab).</summary>
    public Task SetTrackerActiveAsync(Guid id, bool active) => SetArchivedAsync(id, !active);

    public TrackerValue TrackerValueOn(Activity tracker, DateOnly date)
    {
        var entries = EntriesOn(date, tracker.Id).ToList();
        if (tracker.Kind == ActivityKind.Scale)
        {
            return new(tracker.FindOption(entries.LastOrDefault()?.OptionId), 0);
        }

        // An objective per day counts too (trackers made before the daily goal and limit, and Check trackers).
        var daily = tracker.Goal is { Period: GoalPeriod.Day } objective ? objective : null;
        double? goal = daily is { IsLimit: false } ? daily.Target : null;
        double? limit = daily is { IsLimit: true } ? daily.Target : null;
        if (tracker.Kind == ActivityKind.Quantity)
        {
            return new(null, entries.Sum(e => e.Value ?? 0), tracker.DailyGoal ?? goal, tracker.DailyLimit ?? limit, tracker.DailyStretchGoal);
        }

        // A scheduled check done several times a day (#155): its count is the day's goal.
        return new(null, entries.Count, TrackerSchedule.Required(tracker) is > 1 and var times ? times : goal, limit);
    }

    /// <summary>
    /// One step up (+1) or down (-1) for today (or <paramref name="on"/>). A scale moves to the next / previous level, keeping a single entry for the
    /// day; below the first level the day is cleared, and above the last one it is cleared too when
    /// <paramref name="wrap"/> (a tap cycles), otherwise it stays on the last level. A check is done or not, with at most one
    /// entry a day: up checks it (or, with <paramref name="wrap"/>, unchecks it when already checked) and down unchecks it.
    /// Quantities log one more (the default value) or remove the last entry of the day.
    /// <paramref name="on"/> steps another day than today (the calendar's day panel, #115), at the current time of day.
    /// </summary>
    public async Task StepTrackerAsync(Guid id, int direction, bool wrap = false, DateOnly? on = null)
    {
        var tracker = GetActivity(id) ?? throw new KeyNotFoundException($"Activity {id} not found.");
        var day = on ?? Today;
        DateTime? at = day == Today ? null : day.ToDateTime(TimeOnly.FromDateTime(Now));
        var today = EntriesOn(day, id).ToList();

        if (tracker.Kind == ActivityKind.Check)
        {
            // Done or not: at most one entry a day, or its times per day when scheduled (#155). A tap (wrap) checks once
            // more, and clears the day once done; + checks once more; − takes the last check back, or clears a single check.
            var required = TrackerSchedule.Required(tracker);
            if (direction > 0 && today.Count < required)
            {
                await LogAsync(id, at: at);
            }
            else if (direction < 0 && today.Count > 0 && required > 1)
            {
                await DeleteEntryAsync(today[^1].Id);
            }
            else if ((wrap || direction < 0) && today.Count > 0)
            {
                _data.Entries.RemoveAll(e => e.ActivityId == id && e.Date == day);
                await PersistAsync();
            }

            return;
        }

        if (tracker.Kind != ActivityKind.Scale)
        {
            if (direction > 0)
            {
                await LogAsync(id, tracker.Kind == ActivityKind.Quantity ? tracker.DefaultValue ?? 1 : null, at: at);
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

        await SetTrackerLevelAsync(id, next < 0 ? null : tracker.Options[next].Id, on);
    }

    /// <summary>
    /// Adds the steps the phone counted to today's total of a Steps tracker (#193), in a single entry a day.
    /// Nothing happens for no steps.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The tracker does not exist.</exception>
    public async Task AddStepsAsync(Guid id, double steps)
    {
        _ = GetActivity(id) ?? throw new KeyNotFoundException($"Activity {id} not found.");
        if (steps <= 0)
        {
            return;
        }

        if (EntriesOn(Today, id).LastOrDefault() is { } entry)
        {
            entry.Value = (entry.Value ?? 0) + steps;
            entry.Timestamp = Now;
            await PersistAsync();
            return;
        }

        await LogAsync(id, steps);
    }

    /// <summary>
    /// Puts a scale tracker on that level for the day (one level a day), or clears the day when <paramref name="optionId"/>
    /// is null: the palette of Today (#181), where moods are picked, not stepped through.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The tracker or the level does not exist.</exception>
    public async Task SetTrackerLevelAsync(Guid id, string? optionId, DateOnly? on = null)
    {
        var tracker = GetActivity(id) ?? throw new KeyNotFoundException($"Activity {id} not found.");
        if (optionId is not null && tracker.Options.All(o => o.Id != optionId))
        {
            throw new KeyNotFoundException($"Level {optionId} not found.");
        }

        var day = on ?? Today;
        DateTime? at = day == Today ? null : day.ToDateTime(TimeOnly.FromDateTime(Now));
        var today = EntriesOn(day, id).ToList();
        if (optionId is null)
        {
            if (today.Count > 0)
            {
                _data.Entries.RemoveAll(e => e.ActivityId == id && e.Date == day);
                await PersistAsync();
            }

            return;
        }

        if (today.Count == 0)
        {
            await LogAsync(id, optionId: optionId, at: at);
            return;
        }

        foreach (var extra in today.SkipLast(1))
        {
            _data.Entries.Remove(extra); // one level per day
        }

        today[^1].OptionId = optionId;
        today[^1].Timestamp = at ?? Now;
        await PersistAsync();
    }
}
