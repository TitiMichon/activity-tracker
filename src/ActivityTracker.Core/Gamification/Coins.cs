using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Gamification;

/// <summary>A coin shown next to what gives gold (#235).</summary>
public enum CoinState
{
    /// <summary>Nothing to show.</summary>
    None,

    /// <summary>Still to earn: a full coin.</summary>
    Possible,

    /// <summary>Earned.</summary>
    Earned,

    /// <summary>Can't be earned anymore: an empty coin.</summary>
    Lost,
}

/// <summary>Where gold can still be earned (#235), from the rules of <see cref="Rewards"/>.</summary>
public static class Coins
{
    /// <summary>
    /// A tracker's week, for its 7 days in a row: earned once all 7 are logged, lost once a day before today was missed,
    /// still possible otherwise. Nothing for a week to come.
    /// </summary>
    public static CoinState TrackerWeek(TrackerData data, Guid trackerId, DateOnly weekStart, DateOnly today)
    {
        if (weekStart > today)
        {
            return CoinState.None;
        }

        var end = weekStart.AddDays(6);
        var logged = data.Entries.Where(e => e.ActivityId == trackerId && e.Date >= weekStart && e.Date <= end && e.Date <= today)
            .Select(e => e.Date).ToHashSet();
        if (logged.Count == 7)
        {
            return CoinState.Earned;
        }

        for (var day = weekStart; day <= end && day < today; day = day.AddDays(1))
        {
            if (!logged.Contains(day))
            {
                return CoinState.Lost;
            }
        }

        return CoinState.Possible;
    }

    /// <summary>
    /// An activity planned on <paramref name="today"/>: earned once done with its gold, still possible while not done
    /// and the day's gold isn't all given yet.
    /// </summary>
    public static CoinState ActivityToday(TrackerData data, Activity activity, IReadOnlyList<Reward> rewards, DateOnly today)
    {
        if (activity.IsTracker || !ScheduleCalculator.IsDue(activity, today))
        {
            return CoinState.None;
        }

        var withGold = rewards.Where(r => r.Date == today && r.Source == RewardSource.Activity && r.Gold > 0).ToList();
        if (withGold.Any(r => r.ActivityId == activity.Id))
        {
            return CoinState.Earned;
        }

        var done = DayProgress.Of(activity, data.Entries.Where(e => e.Date == today), today).IsDone;
        return !done && withGold.Count < Rewards.ActivitiesWithGoldPerDay ? CoinState.Possible : CoinState.None;
    }

    /// <summary>An activity's weekly objective this week: earned once met, still possible while the week's gold for objectives is left.</summary>
    public static CoinState Objective(TrackerData data, Activity activity, IReadOnlyList<Reward> rewards, DateOnly today)
    {
        if (activity.IsTracker || activity.Goal is not { Period: GoalPeriod.Week })
        {
            return CoinState.None;
        }

        var weekStart = CalendarMath.StartOfWeek(today, data.Settings.FirstDayOfWeek);
        var met = rewards.Where(r => r.Date >= weekStart && r.Source == RewardSource.WeeklyObjective).ToList();
        if (met.Any(r => r.ActivityId == activity.Id))
        {
            return CoinState.Earned;
        }

        return met.Count < Rewards.WeeklyObjectivesPerWeek ? CoinState.Possible : CoinState.None;
    }
}
