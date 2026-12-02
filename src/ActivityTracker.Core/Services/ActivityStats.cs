using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>How an activity's day looks in the Activities tab's week view (#119).</summary>
public enum ActivityDayState
{
    /// <summary>Not planned and nothing logged: an empty square.</summary>
    None,

    /// <summary>Done (as many times as the day asks): full color.</summary>
    Done,

    /// <summary>Logged, but fewer times than the day asks (e.g. 3 of 8): the color, as strong as the progress.</summary>
    Partial,

    /// <summary>Planned on a past day and not done: an outline.</summary>
    Missed,

    /// <summary>Planned today or later, not done yet: a faint outline.</summary>
    Planned,
}

/// <param name="Progress">0 to 1: the share of the day's times done (1 when done).</param>
public sealed record ActivityDay(DateOnly Date, ActivityDayState State, double Progress);

/// <summary>Where an activity stands today, for its block in the Activities list (#119).</summary>
/// <param name="DoneToday">Done today (as many times as the day asks).</param>
/// <param name="Next">The next day it is planned and not done yet, today included; null when nothing is planned.</param>
public sealed record ActivityStatus(bool DoneToday, DateOnly? Next)
{
    /// <summary>How far ahead <see cref="Next"/> is looked for.</summary>
    public const int LookAheadDays = 366;

    /// <summary>"✓" when done today, else the next planned day: "Today", a weekday within the week ("Thu"), or a date ("3 Dec").</summary>
    public string Text(DateOnly today) => DoneToday ? "✓"
        : Next is not { } next ? ""
        : next == today ? "Today"
        : next.DayNumber - today.DayNumber < 7 ? next.ToString("ddd")
        : next.Year == today.Year ? next.ToString("d MMM")
        : next.ToString("d MMM yyyy");
}

/// <summary>The stats card of an activity in the Activities tab (#119).</summary>
/// <param name="Periods">This week, this month and its lifetime (times = <see cref="TrackerPeriodStats.Entries"/>).</param>
/// <param name="Goal">Progress of its objective in the current period, null without one.</param>
public sealed record ActivityStats(IReadOnlyList<TrackerPeriodStats> Periods, int CurrentStreak, int BestStreak, GoalProgress? Goal)
{
    public static ActivityStats Of(Activity activity, IEnumerable<Entry> entries, DateOnly today, DayOfWeek firstDay)
    {
        var mine = entries.Where(e => e.ActivityId == activity.Id).ToList();
        return new(
            TrackerStats.All(activity, mine, today, firstDay),
            StreakCalculator.Current(activity, mine, today, firstDay),
            StreakCalculator.Longest(activity, mine, today, firstDay),
            GoalCalculator.Progress(activity, mine, today, firstDay));
    }
}

public static class ActivityWeek
{
    /// <summary>
    /// Judges an activity's day: done (full) or partly done when something is logged, else missed when it was planned on
    /// a past day, planned when it is planned today or later, and nothing otherwise. Today is not over: planned, not missed.
    /// </summary>
    /// <param name="entries">The activity's entries (others are ignored).</param>
    public static ActivityDay Day(Activity activity, IEnumerable<Entry> entries, DateOnly date, DateOnly today)
    {
        var progress = DayProgress.Of(activity, entries, date);
        if (progress.IsDone)
        {
            return new(date, ActivityDayState.Done, 1);
        }

        if (progress.Count > 0)
        {
            return new(date, ActivityDayState.Partial, (double)progress.Count / progress.Required);
        }

        if (!ScheduleCalculator.IsDue(activity, date))
        {
            return new(date, ActivityDayState.None, 0);
        }

        return new(date, date < today ? ActivityDayState.Missed : ActivityDayState.Planned, 0);
    }

    /// <summary>The seven days of the week containing <paramref name="date"/>.</summary>
    public static IReadOnlyList<ActivityDay> Days(Activity activity, IEnumerable<Entry> entries, DateOnly date, DateOnly today, DayOfWeek firstDay)
    {
        var mine = entries.Where(e => e.ActivityId == activity.Id).ToList();
        return [.. TrackerWeek.Days(date, firstDay).Select(d => Day(activity, mine, d, today))];
    }

    /// <summary>Done today, and the next planned day not done yet (today included).</summary>
    public static ActivityStatus Status(Activity activity, IEnumerable<Entry> entries, DateOnly today)
    {
        var mine = entries.Where(e => e.ActivityId == activity.Id).ToList();
        var done = DayProgress.Of(activity, mine, today).IsDone;
        var from = done ? today.AddDays(1) : today;
        var next = ScheduleCalculator.DueDates(activity, from, today.AddDays(ActivityStatus.LookAheadDays)).Select(d => (DateOnly?)d).FirstOrDefault();
        return new(done, next);
    }
}
