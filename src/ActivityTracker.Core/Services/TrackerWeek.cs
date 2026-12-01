using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>How a tracker's day looks in the Track tab's week view (#99).</summary>
public enum TrackerDayState
{
    /// <summary>Nothing logged, not judged (a day to come, or before the tracker started): transparent.</summary>
    Empty,

    /// <summary>Checked (or something logged, without a target): full color.</summary>
    Done,

    /// <summary>On the way to its goal or objective: the color, as strong as the progress (<see cref="TrackerDay.Progress"/>).</summary>
    Progress,

    /// <summary>The goal or objective is reached: full color and a check.</summary>
    Met,

    /// <summary>Under the limit: green.</summary>
    UnderLimit,

    /// <summary>Right at the limit: orange.</summary>
    AtLimit,

    /// <summary>Over the limit: red.</summary>
    OverLimit,

    /// <summary>A scale's level: its color (<see cref="TrackerDay.Color"/>).</summary>
    Level,
}

/// <param name="Color">The color to show (the tracker's or the level's); null for the limit states, which use green, orange and red.</param>
/// <param name="Progress">0 to 1: how far toward the goal or objective (1 when met or done).</param>
public sealed record TrackerDay(DateOnly Date, TrackerDayState State, string? Color, double Progress, TrackerValue Value);

public static class TrackerWeek
{
    /// <summary>The seven days of the week containing <paramref name="date"/>.</summary>
    public static IReadOnlyList<DateOnly> Days(DateOnly date, DayOfWeek firstDay)
    {
        var start = CalendarMath.StartOfWeek(date, firstDay);
        return Enumerable.Range(0, 7).Select(start.AddDays).ToList();
    }

    /// <summary>
    /// Judges a tracker's day.
    /// <list type="bullet">
    /// <item>Scale: the color of the level picked that day.</item>
    /// <item>With a daily limit (or an "at most" objective): green under it, orange at it, red over it; for an objective over a
    /// longer period, what was logged in the period up to that day counts.</item>
    /// <item>With a daily goal (or an "at least" objective): the color grows with the progress, and a check once reached; for an
    /// objective over a longer period, days with something logged show the period's progress up to that day.</item>
    /// <item>Otherwise: full color when something is logged (a Check tracker with at least one entry is done).</item>
    /// </list>
    /// Days to come stay empty, and so do days before the tracker started when nothing was logged.
    /// </summary>
    /// <param name="value">The tracker's value on <paramref name="date"/> (<c>TrackerService.TrackerValueOn</c>).</param>
    /// <param name="entries">The tracker's entries, for objectives over a period longer than a day.</param>
    public static TrackerDay Day(Activity tracker, TrackerValue value, IEnumerable<Entry> entries, DateOnly date, DateOnly today, DayOfWeek firstDay)
    {
        TrackerDay Make(TrackerDayState state, double progress = 1, string? color = null) =>
            new(date, state, color ?? (state is TrackerDayState.UnderLimit or TrackerDayState.AtLimit or TrackerDayState.OverLimit ? null : tracker.Color), progress, value);

        if (date > today || (date < tracker.StartDate && value.IsEmpty))
        {
            return Make(TrackerDayState.Empty, 0);
        }

        if (tracker.Kind == ActivityKind.Scale)
        {
            return value.Level is null ? Make(TrackerDayState.Empty, 0) : Make(TrackerDayState.Level, 1, TrackerDisplay.Color(tracker, value));
        }

        var objective = tracker.Goal is { Period: not GoalPeriod.Day } goal ? goal : null;
        if (value.Limit is { } limit)
        {
            return Limit(value.Total, limit);
        }

        if (objective is { IsLimit: true })
        {
            return Limit(SoFar(objective), objective.Target);
        }

        if (value.Goal is { } target && tracker.Kind != ActivityKind.Check)
        {
            return Toward(value.Total, target);
        }

        if (objective is not null)
        {
            return value.IsEmpty ? Make(TrackerDayState.Empty, 0) : Toward(SoFar(objective), objective.Target);
        }

        if (value.Goal is { } checks && checks > 1)
        {
            return Toward(value.Total, checks); // "3 times a day", from before trackers toggled
        }

        return value.IsEmpty ? Make(TrackerDayState.Empty, 0) : Make(TrackerDayState.Done);

        TrackerDay Limit(double soFar, double max) =>
            soFar < max ? Make(TrackerDayState.UnderLimit) : soFar == max ? Make(TrackerDayState.AtLimit) : Make(TrackerDayState.OverLimit);

        TrackerDay Toward(double current, double max)
        {
            if (current <= 0)
            {
                return Make(TrackerDayState.Empty, 0);
            }

            var progress = max <= 0 ? 1 : Math.Min(1, current / max);
            return progress >= 1 ? Make(TrackerDayState.Met) : Make(TrackerDayState.Progress, progress);
        }

        double SoFar(Goal goal)
        {
            var (start, _) = GoalCalculator.PeriodRange(tracker, goal.Period, date, firstDay);
            return GoalCalculator.Measure(tracker, goal.Metric, entries.Where(e => e.ActivityId == tracker.Id && e.Date >= start && e.Date <= date));
        }
    }
}
