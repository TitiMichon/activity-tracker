using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// When a Check tracker is due (#155), e.g. the bins on Tuesday and Friday, or the cats' litter every 3 days. A tracker
/// without a plan (<see cref="Frequency.None"/>, the default) is there every day, as before.
/// </summary>
public static class TrackerSchedule
{
    /// <summary>A Check tracker with a plan: it shows on Today only on the days it is due.</summary>
    public static bool IsScheduled(Activity tracker) =>
        tracker is { Kind: ActivityKind.Check } && tracker.Schedule.Frequency != Frequency.None;

    /// <summary>The checks that make a day done: <see cref="Schedule.TimesPerDay"/> for a scheduled tracker, else 1.</summary>
    public static int Required(Activity tracker) => IsScheduled(tracker) ? Math.Max(1, tracker.Schedule.TimesPerDay) : 1;

    /// <summary>
    /// The tracker is due on <paramref name="date"/>. Every N days counts from the last day checked before
    /// <paramref name="date"/> (from the start date before the first check): a late check stays due until it is done, and
    /// the next one comes N days after it.
    /// </summary>
    public static bool IsDue(Activity tracker, DateOnly date, IEnumerable<Entry> entries)
    {
        if (!IsScheduled(tracker))
        {
            return !tracker.Archived && date >= tracker.StartDate;
        }

        if (tracker.Schedule.Frequency != Frequency.EveryNDays)
        {
            return ScheduleCalculator.IsDue(tracker, date);
        }

        if (tracker.Archived || date < tracker.StartDate || (tracker.Deadline is { } deadline && date > deadline))
        {
            return false;
        }

        var last = entries.Where(e => e.ActivityId == tracker.Id && e.Date < date)
            .Select(e => (DateOnly?)e.Date)
            .Max();
        return last is not { } day || date.DayNumber - day.DayNumber >= Math.Max(1, tracker.Schedule.Interval);
    }

    /// <summary>Shown on Today that day: always without a plan; with one, when due or checked anyway.</summary>
    public static bool IsShown(Activity tracker, DateOnly date, IEnumerable<Entry> entries)
    {
        if (!IsScheduled(tracker))
        {
            return true;
        }

        var list = entries as IReadOnlyCollection<Entry> ?? entries.ToList();
        return IsDue(tracker, date, list) || list.Any(e => e.ActivityId == tracker.Id && e.Date == date);
    }
}
