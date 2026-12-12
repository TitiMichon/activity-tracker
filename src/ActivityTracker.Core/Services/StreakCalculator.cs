using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Streaks count consecutive "expected" days that are done
/// (at least <see cref="Schedule.TimesPerDay"/> entries).
/// For unscheduled activities every day is expected; otherwise only due days count
/// and non-due days neither extend nor break the streak.
/// With an "at most" goal (a limit), a streak counts consecutive days within the limit instead, every day from the
/// start date (see <see cref="GoalCalculator.LimitDays"/>): today only counts once it is over, but going over the limit
/// today breaks it at once.
/// </summary>
public static class StreakCalculator
{
    private const int MaxLookbackDays = 3650;

    public static int Current(Activity activity, IEnumerable<Entry> entries, DateOnly today, DayOfWeek firstDay = DayOfWeek.Monday)
    {
        if (activity.Goal is { IsLimit: true })
        {
            return LimitRuns(activity, entries, today, firstDay).Current;
        }

        var mine = entries.Where(e => e.ActivityId == activity.Id).ToList();
        var days = ActiveDays(activity, mine);
        var streak = 0;
        for (var i = 0; i < MaxLookbackDays; i++)
        {
            var d = today.AddDays(-i);
            if (d < activity.StartDate && !days.Contains(d))
            {
                break;
            }

            if (!IsExpected(activity, d, mine))
            {
                continue;
            }

            if (days.Contains(d))
            {
                streak++;
            }
            else if (d != today)
            {
                // Today is not over yet: missing today doesn't break the streak.
                break;
            }
        }

        return streak;
    }

    public static int Longest(Activity activity, IEnumerable<Entry> entries, DateOnly today, DayOfWeek firstDay = DayOfWeek.Monday)
    {
        if (activity.Goal is { IsLimit: true })
        {
            return LimitRuns(activity, entries, today, firstDay).Longest;
        }

        var mine = entries.Where(e => e.ActivityId == activity.Id).ToList();
        var days = ActiveDays(activity, mine);
        if (days.Count == 0)
        {
            return 0;
        }

        var first = days.Min() < activity.StartDate ? days.Min() : activity.StartDate;
        int best = 0, run = 0;
        for (var d = first; d <= today; d = d.AddDays(1))
        {
            if (!IsExpected(activity, d, mine))
            {
                continue;
            }

            if (days.Contains(d))
            {
                run++;
                best = Math.Max(best, run);
            }
            else if (d != today)
            {
                run = 0;
            }
        }

        return best;
    }

    /// <summary>
    /// Runs of days within an "at most" goal. Today is not over yet: within the limit it doesn't count yet, but over the
    /// limit it already breaks the streak.
    /// </summary>
    private static (int Current, int Longest) LimitRuns(Activity activity, IEnumerable<Entry> entries, DateOnly today, DayOfWeek firstDay)
    {
        int best = 0, run = 0;
        foreach (var day in GoalCalculator.LimitDays(activity, entries, activity.StartDate, today, firstDay))
        {
            if (!day.Within)
            {
                run = 0;
            }
            else if (day.Date != today)
            {
                run++;
                best = Math.Max(best, run);
            }
        }

        return (run, best);
    }

    private static bool IsExpected(Activity activity, DateOnly date, IReadOnlyCollection<Entry> mine) =>
        activity.Schedule.Frequency == Frequency.None || ScheduleCalculator.IsDue(activity, date, mine);

    private static HashSet<DateOnly> ActiveDays(Activity activity, IEnumerable<Entry> entries) =>
        entries.Where(e => e.ActivityId == activity.Id)
            .GroupBy(e => e.Date)
            .Where(g => g.Count() >= DayProgress.RequiredFor(activity))
            .Select(g => g.Key)
            .ToHashSet();
}
