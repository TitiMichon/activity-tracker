using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>The stats of an activity in the Activities tab (#119; its Stats and Objectives lists since #125).</summary>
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

    /// <summary>
    /// <paramref name="total"/> in hours when <paramref name="activity"/> is a Quantity measured in time ("min",
    /// "minutes", "h", "hours"…); null otherwise.
    /// </summary>
    public static double? Hours(Activity activity, double total) => activity.Kind != ActivityKind.Quantity ? null
        : (activity.Unit ?? "").Trim().ToLowerInvariant() switch
        {
            "min" or "mins" or "minute" or "minutes" or "mn" => total / 60,
            "h" or "hr" or "hrs" or "hour" or "hours" => total,
            "s" or "sec" or "secs" or "second" or "seconds" => total / 3600,
            _ => null,
        };
}
