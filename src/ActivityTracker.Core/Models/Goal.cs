using System.Text.Json.Serialization;

namespace ActivityTracker.Core.Models;

public enum GoalPeriod
{
    Day,
    Week,
    Month,
    Year,

    /// <summary>From the start date up to the deadline (or today if there is none).</summary>
    Total,
}

public enum GoalMetric
{
    /// <summary>Number of entries in the period.</summary>
    Count,

    /// <summary>Sum of entry values in the period (Quantity activities).</summary>
    Sum,
}

public enum GoalDirection
{
    /// <summary>Reach the target: "at least 3 times per week".</summary>
    AtLeast,

    /// <summary>Stay within the target: "at most 5 cigarettes per day". Staying under is the success.</summary>
    AtMost,
}

/// <summary>An objective such as "3 times per week", "500 pages before the deadline" or "at most 2 coffees a day".</summary>
public sealed class Goal
{
    public GoalPeriod Period { get; set; } = GoalPeriod.Week;

    public GoalMetric Metric { get; set; } = GoalMetric.Count;

    public double Target { get; set; } = 3;

    /// <summary>
    /// Optional in the JSON (no schema change): goals saved before it existed read as "at least",
    /// and "at least" is not written, so older apps see the same data as before.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public GoalDirection Direction { get; set; } = GoalDirection.AtLeast;

    /// <summary>True for an "at most" goal (a limit).</summary>
    [JsonIgnore]
    public bool IsLimit => Direction == GoalDirection.AtMost;
}
