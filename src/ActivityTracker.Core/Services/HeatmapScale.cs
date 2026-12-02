using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// How a day's value colors a heatmap cell (#126). There is no legend: each scale reads on its own.
/// <list type="bullet">
/// <item><b>Activities</b> (the Activities tab's heatmaps): a <b>Scale</b> takes the day's level color, full; a
/// <b>Check</b> is done (full) or not (empty); a <b>Quantity</b> counts in steps of its set amount, its default value
/// (e.g. 30 min), else its daily goal ("at least 60 min per day"): nothing is empty, then up to 1 step is level 1, 2 steps
/// level 2, 3 steps level 3 and 4 steps or more level 4, in the activity's color. A Quantity without a set amount is
/// relative to the period's busiest day. An "at most" goal keeps its own reading (<see cref="HeatmapBuilder.LimitLevel"/>).</item>
/// <item><b>Trackers</b> (the Track tab's stats): a <b>Scale</b> takes the day's level color, full; a <b>Check</b> is done
/// or not; a <b>Quantity</b> is as strong as its amount (<see cref="HeatmapCell.Intensity"/>, 0 to 1), full at its daily
/// goal or limit, else at the period's highest value, in the tracker's color.</item>
/// </list>
/// </summary>
public static class HeatmapScale
{
    /// <summary>
    /// The amount one level of an activity's heatmap stands for: its default value, else the target of a daily "at least"
    /// goal on the total; null for a Check or a Scale, or a Quantity without either.
    /// </summary>
    public static double? Step(Activity activity) => activity.Kind != ActivityKind.Quantity ? null
        : activity.DefaultValue is double value and > 0 ? value
        : activity.Goal is { Period: GoalPeriod.Day, Metric: GoalMetric.Sum, IsLimit: false, Target: > 0 } goal ? goal.Target
        : null;

    /// <summary>The level (0 to <see cref="HeatmapBuilder.MaxLevel"/>) of <paramref name="value"/> counted in steps.</summary>
    public static int StepLevel(double value, double step) =>
        value <= 0 || step <= 0 ? 0 : Math.Clamp((int)Math.Floor(value / step), 1, HeatmapBuilder.MaxLevel);

    /// <summary>
    /// The level of a day of <paramref name="activity"/> (an activity or a tracker, without an "at most" goal) that has
    /// <paramref name="entryCount"/> entries adding up to <paramref name="value"/>; <paramref name="max"/> is the period's
    /// highest day value.
    /// </summary>
    public static int Level(Activity activity, double value, int entryCount, double max)
    {
        if (entryCount == 0)
        {
            return 0;
        }

        if (activity.Kind != ActivityKind.Quantity)
        {
            return HeatmapBuilder.MaxLevel; // a level's color, or done
        }

        if (activity.IsTracker)
        {
            return value <= 0 ? 0 : Math.Clamp((int)Math.Ceiling(Intensity(activity, value, max) * HeatmapBuilder.MaxLevel), 1, HeatmapBuilder.MaxLevel);
        }

        return Step(activity) is { } step ? StepLevel(value, step) : HeatmapBuilder.Level(value, max);
    }

    /// <summary>
    /// How strong a Quantity tracker's cell is, from 0 to 1: <paramref name="value"/> over its daily goal or limit, else
    /// over <paramref name="max"/> (the period's highest value), and no more than 1.
    /// </summary>
    public static double Intensity(Activity tracker, double value, double max)
    {
        var full = tracker.DailyGoal is double goal and > 0 ? goal
            : tracker.DailyLimit is double limit and > 0 ? limit
            : max;
        return value <= 0 || full <= 0 ? 0 : Math.Min(1, value / full);
    }

    /// <summary>The cell's own strength: a Quantity tracker's day with something logged; null otherwise (its level says it).</summary>
    public static double? CellIntensity(Activity? activity, double value, int entryCount, double max) =>
        activity is { IsTracker: true, Kind: ActivityKind.Quantity } && entryCount > 0 ? Intensity(activity, value, max) : null;
}
