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
    /// An activity today (#249): earned once logged (or a planned day done), still possible until then. Not for a limit
    /// ("at most"): logging it gives nothing; nor once its weekly objective was met earlier in the week (#269).
    /// </summary>
    public static CoinState ActivityToday(TrackerData data, Activity activity, IReadOnlyList<Reward> rewards, DateOnly today)
    {
        if (activity.IsTracker || activity.Archived || today < activity.StartDate || activity.Goal is { IsLimit: true })
        {
            return CoinState.None;
        }

        if (Rewards.HasStepsGold(activity, today))
        {
            // Its own gold (#288): earned once the stretch is reached.
            return StepsGoldEarned(activity, rewards, today) >= Rewards.StepsGoldMax(activity) ? CoinState.Earned : CoinState.Possible;
        }

        if (rewards.Any(r => r.Date == today && r.Source == RewardSource.Activity && r.ActivityId == activity.Id && r.Gold > 0))
        {
            return CoinState.Earned;
        }

        return Rewards.ObjectiveMetBefore(data, activity, today) ? CoinState.None : CoinState.Possible;
    }

    /// <summary>The gold an activity can still give today (#269, #288).</summary>
    public static int ActivityGoldLeft(TrackerData data, Activity activity, IReadOnlyList<Reward> rewards, DateOnly today) =>
        ActivityToday(data, activity, rewards, today) != CoinState.Possible ? 0
        : Rewards.HasStepsGold(activity, today) ? Rewards.StepsGoldMax(activity) - StepsGoldEarned(activity, rewards, today)
        : Rewards.ActivityGold;

    private static int StepsGoldEarned(Activity activity, IReadOnlyList<Reward> rewards, DateOnly today) =>
        rewards.Where(r => r.Date == today && r.Source == RewardSource.Activity && r.ActivityId == activity.Id).Sum(r => r.Gold);

    /// <summary>An activity's weekly objective this week: earned once met, still possible until then.</summary>
    public static CoinState Objective(TrackerData data, Activity activity, IReadOnlyList<Reward> rewards, DateOnly today)
    {
        if (activity.IsTracker || activity.Goal is not { Period: GoalPeriod.Week })
        {
            return CoinState.None;
        }

        var weekStart = CalendarMath.StartOfWeek(today, data.Settings.FirstDayOfWeek);
        return rewards.Any(r => r.Date >= weekStart && r.Source == RewardSource.WeeklyObjective && r.ActivityId == activity.Id)
            ? CoinState.Earned
            : CoinState.Possible;
    }
}
