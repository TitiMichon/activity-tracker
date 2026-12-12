using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>Answers "is this activity planned on that day?".</summary>
public static class ScheduleCalculator
{
    /// <summary>
    /// Planned that day, with what was logged: an activity every N days comes N days after the last time it was done
    /// (#334). Done late, the late day is the planned one, and the next comes N days after it; a planned day caught up
    /// before the next one is not a miss. Done early, the next comes N days after it too. Other plans stay fixed.
    /// </summary>
    public static bool IsDue(Activity activity, DateOnly date, IEnumerable<Entry> entries)
    {
        if (activity.Schedule.Frequency != Frequency.EveryNDays || activity.IsTracker || !IsDue(activity, activity.StartDate, date))
        {
            return IsDue(activity, date);
        }

        var n = Math.Max(1, activity.Schedule.Interval);
        var anchor = activity.StartDate.AddDays(-n); // as if done N days before the start: the start is the first planned day
        var doneThatDay = false;
        DateOnly? nextDone = null;
        foreach (var entry in entries)
        {
            if (entry.ActivityId != activity.Id || entry.Date < activity.StartDate)
            {
                continue;
            }

            if (entry.Date < date)
            {
                anchor = entry.Date > anchor ? entry.Date : anchor;
            }
            else if (entry.Date == date)
            {
                doneThatDay = true;
            }
            else if (nextDone is not { } next || entry.Date < next)
            {
                nextDone = entry.Date;
            }
        }

        var since = date.DayNumber - anchor.DayNumber;
        return doneThatDay
            ? since >= n
            : since % n == 0 && !(nextDone is { } caughtUp && caughtUp.DayNumber - date.DayNumber < n);
    }

    /// <summary>On the fixed grid: within the start date and the deadline, on the plan's days (every N days from the start).</summary>
    public static bool IsDue(Activity activity, DateOnly date)
    {
        if (activity.Archived || date < activity.StartDate)
        {
            return false;
        }

        if (activity.Deadline is { } deadline && date > deadline)
        {
            return false;
        }

        var schedule = activity.Schedule;
        return schedule.Frequency switch
        {
            Frequency.None => false,
            Frequency.Daily => true,
            Frequency.Weekly => schedule.DaysOfWeek.Count == 0
                ? date.DayOfWeek == activity.StartDate.DayOfWeek
                : schedule.DaysOfWeek.Contains(date.DayOfWeek),
            Frequency.Monthly => date.Day == Math.Clamp(schedule.DayOfMonth, 1, DateTime.DaysInMonth(date.Year, date.Month)),
            Frequency.EveryNDays => (date.DayNumber - activity.StartDate.DayNumber) % Math.Max(1, schedule.Interval) == 0,
            _ => false,
        };
    }

    /// <summary>Within the start date and the deadline, not archived.</summary>
    private static bool IsDue(Activity activity, DateOnly start, DateOnly date) =>
        !activity.Archived && date >= start && !(activity.Deadline is { } deadline && date > deadline);

    public static IEnumerable<DateOnly> DueDates(Activity activity, DateOnly from, DateOnly to)
    {
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (IsDue(activity, d))
            {
                yield return d;
            }
        }
    }

    /// <summary>Human-readable summary, e.g. "Mon, Wed, Fri".</summary>
    public static string Describe(Schedule schedule) => schedule.Frequency switch
    {
        Frequency.None => "Anytime",
        Frequency.Daily => "Every day",
        Frequency.Weekly when schedule.DaysOfWeek.Count is 0 or 7 => schedule.DaysOfWeek.Count == 7 ? "Every day" : "Weekly",
        Frequency.Weekly => string.Join(", ", OrderedWeek(DayOfWeek.Monday)
            .Where(schedule.DaysOfWeek.Contains)
            .Select(d => d.ToString()[..3])),
        Frequency.Monthly => $"Monthly on day {schedule.DayOfMonth}",
        Frequency.EveryNDays => $"Every {Math.Max(1, schedule.Interval)} days",
        _ => "",
    };

    public static IEnumerable<DayOfWeek> OrderedWeek(DayOfWeek firstDay) =>
        Enumerable.Range(0, 7).Select(i => (DayOfWeek)(((int)firstDay + i) % 7));
}
