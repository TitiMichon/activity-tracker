using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// When an activity's next planned session is (#157), for the Activities list: "Today" while today's isn't done yet,
/// "Tomorrow", the weekday within the week ("Thursday"), else the date ("4 Jan").
/// </summary>
public static class NextSession
{
    /// <summary>How far ahead to look: a monthly plan always has a day in it.</summary>
    private const int Horizon = 400;

    /// <summary>The next day it is planned, from today (when not done yet) on; null without a plan or once it ended.</summary>
    public static DateOnly? Date(Activity activity, IEnumerable<Entry> entries, DateOnly today)
    {
        if (activity.Schedule.Frequency == Frequency.None || activity.Archived)
        {
            return null;
        }

        var list = entries as IReadOnlyCollection<Entry> ?? entries.ToList();
        var from = ScheduleCalculator.IsDue(activity, today, list) && DayProgress.Of(activity, list, today).IsDone ? today.AddDays(1) : today;
        for (var day = from; day <= today.AddDays(Horizon); day = day.AddDays(1))
        {
            if (ScheduleCalculator.IsDue(activity, day, list))
            {
                return day;
            }
        }

        return null;
    }

    /// <summary>"Today", "Tomorrow", "Thursday", "4 Jan"; "Anytime" without a plan, "Ended" past its deadline.</summary>
    public static string Text(Activity activity, IEnumerable<Entry> entries, DateOnly today)
    {
        if (activity.Archived)
        {
            return "Archived";
        }

        if (activity.Schedule.Frequency == Frequency.None)
        {
            return "Anytime";
        }

        return Date(activity, entries, today) is not { } next ? "Ended" : (next.DayNumber - today.DayNumber) switch
        {
            0 => "Today",
            1 => "Tomorrow",
            < 7 => next.DayOfWeek.ToString(),
            _ => next.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture),
        };
    }
}
