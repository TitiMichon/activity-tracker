using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <param name="Direction">"At least" (reach the target) or "at most" (stay within it).</param>
public sealed record GoalProgress(DateOnly Start, DateOnly End, double Current, double Target, GoalDirection Direction = GoalDirection.AtLeast)
{
    public bool IsLimit => Direction == GoalDirection.AtMost;

    /// <summary>How full the bar is: the share of the target reached, or of the allowance used for a limit. Capped at 1.</summary>
    public double Ratio => Target <= 0 ? (IsLimit && Current > 0 ? 1 : 0) : Math.Min(1, Current / Target);

    /// <summary>Target reached, or (for a limit) still within it.</summary>
    public bool IsMet => IsLimit ? Current <= Target : Current >= Target;

    /// <summary>A limit that has been exceeded.</summary>
    public bool IsOver => IsLimit && Current > Target;

    /// <summary>Still to do to reach the target, or still allowed before reaching the limit.</summary>
    public double Remaining => Math.Max(0, Target - Current);

    /// <summary>How far above the limit (0 when within it or for an "at least" goal).</summary>
    public double Excess => IsOver ? Current - Target : 0;

    /// <summary>
    /// Once the target is reached, the same progress toward a second, higher target (#198: 6,000 steps, then 10,000);
    /// else this one.
    /// </summary>
    public GoalProgress Then(double? stretch) =>
        !IsLimit && IsMet && stretch is { } next && next > Target ? this with { Target = next } : this;
}

/// <summary>A day judged against an "at most" goal.</summary>
/// <param name="SoFar">Measured in the goal's period from its start up to this day included.</param>
/// <param name="Within">True when <paramref name="SoFar"/> stays within the limit: the day is a success.</param>
public sealed record LimitDay(DateOnly Date, double SoFar, bool Within);

/// <summary>Computes objective progress for the period containing a given date.</summary>
public static class GoalCalculator
{
    public static (DateOnly Start, DateOnly End) PeriodRange(Activity activity, GoalPeriod period, DateOnly date, DayOfWeek firstDay) => period switch
    {
        GoalPeriod.Day => (date, date),
        GoalPeriod.Week => (CalendarMath.StartOfWeek(date, firstDay), CalendarMath.StartOfWeek(date, firstDay).AddDays(6)),
        GoalPeriod.Month => (CalendarMath.StartOfMonth(date), CalendarMath.EndOfMonth(date)),
        GoalPeriod.Year => (new DateOnly(date.Year, 1, 1), new DateOnly(date.Year, 12, 31)),
        GoalPeriod.Total => (activity.StartDate, activity.Deadline ?? date),
        _ => throw new ArgumentOutOfRangeException(nameof(period)),
    };

    public static double Measure(Activity activity, GoalMetric metric, IEnumerable<Entry> entries) =>
        metric == GoalMetric.Sum && activity.Kind == ActivityKind.Quantity
            ? entries.Sum(e => e.Value ?? 0)
            : entries.Count();

    /// <returns>Null when the activity has no goal.</returns>
    public static GoalProgress? Progress(Activity activity, IEnumerable<Entry> allEntries, DateOnly date, DayOfWeek firstDay)
    {
        if (activity.Goal is not { } goal)
        {
            return null;
        }

        var (start, end) = PeriodRange(activity, goal.Period, date, firstDay);
        var inPeriod = allEntries.Where(e => e.ActivityId == activity.Id && e.Date >= start && e.Date <= end);
        return new GoalProgress(start, end, Measure(activity, goal.Metric, inPeriod), goal.Target, goal.Direction);
    }

    /// <summary>
    /// Judges each day from <paramref name="from"/> to <paramref name="to"/> against an "at most" goal: a day is within
    /// the limit when what was logged in its period so far (that day for a daily limit, the week up to that day for a
    /// weekly one…) does not exceed the target. Only days from the start date up to the deadline are judged, every
    /// day whatever the schedule: a limit applies every day.
    /// </summary>
    /// <returns>The judged days in order; empty when the activity has no "at most" goal.</returns>
    public static IReadOnlyList<LimitDay> LimitDays(Activity activity, IEnumerable<Entry> entries, DateOnly from, DateOnly to, DayOfWeek firstDay)
    {
        if (activity.Goal is not { IsLimit: true } goal)
        {
            return [];
        }

        var first = from > activity.StartDate ? from : activity.StartDate;
        var last = activity.Deadline is { } deadline && deadline < to ? deadline : to;
        var days = new List<LimitDay>();
        if (first > last)
        {
            return days;
        }

        var perDay = entries.Where(e => e.ActivityId == activity.Id)
            .GroupBy(e => e.Date)
            .ToDictionary(g => g.Key, g => Measure(activity, goal.Metric, g));

        DateOnly? periodStart = null;
        double soFar = 0;
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            var (start, _) = PeriodRange(activity, goal.Period, day, firstDay);
            if (start != periodStart)
            {
                // The first judged day may be in the middle of a period: count what was logged earlier in it.
                // A later period starts on the day itself, with nothing logged before it.
                soFar = periodStart is null ? perDay.Where(kv => kv.Key >= start && kv.Key < day).Sum(kv => kv.Value) : 0;
                periodStart = start;
            }

            soFar += perDay.GetValueOrDefault(day);
            days.Add(new LimitDay(day, soFar, soFar <= goal.Target));
        }

        return days;
    }

    public static string Describe(Activity activity)
    {
        if (activity.Goal is not { } goal)
        {
            return "";
        }

        var what = goal.Metric == GoalMetric.Sum && activity.Kind == ActivityKind.Quantity
            ? $"{goal.Target:0.##} {activity.Unit}".TrimEnd()
            : $"{goal.Target:0.##}×";
        var when = goal.Period switch
        {
            GoalPeriod.Day => "per day",
            GoalPeriod.Week => "per week",
            GoalPeriod.Month => "per month",
            GoalPeriod.Year => "per year",
            _ => activity.Deadline is { } d ? $"by {d:yyyy-MM-dd}" : "in total",
        };
        return goal.IsLimit ? $"at most {what} {when}" : $"{what} {when}";
    }
}
