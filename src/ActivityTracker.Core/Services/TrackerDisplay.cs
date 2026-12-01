using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>How a tracker shows in the Track tab: its color of the day and whether its goal or objective is met.</summary>
public static class TrackerDisplay
{
    /// <summary>
    /// The color of a tracker on a day: the level's color for a scale that uses its scale colors
    /// (<see cref="Activity.UseScaleColors"/>) once a level is picked, else the tracker's own color.
    /// </summary>
    public static string Color(Activity tracker, TrackerValue value) =>
        tracker is { Kind: ActivityKind.Scale, UseScaleColors: true } && value.Level is { } level && !string.IsNullOrWhiteSpace(level.Color)
            ? level.Color
            : tracker.Color;

    /// <summary>
    /// The objective (<see cref="Activity.Goal"/>, "at least") is reached in its period containing <paramref name="date"/>.
    /// A limit ("at most") is never "met": staying under it is shown by the colors instead.
    /// </summary>
    public static bool ObjectiveMet(Activity tracker, IEnumerable<Entry> entries, DateOnly date, DayOfWeek firstDay) =>
        tracker.Goal is { IsLimit: false } && GoalCalculator.Progress(tracker, entries, date, firstDay) is { IsMet: true };

    /// <summary>The small check of a block: the daily goal is reached, or the objective of the period is.</summary>
    public static bool GoalMet(Activity tracker, TrackerValue value, IEnumerable<Entry> entries, DateOnly date, DayOfWeek firstDay) =>
        value.GoalReached || ObjectiveMet(tracker, entries, date, firstDay);

    /// <summary>
    /// A Check tracker without a daily target: a single check button (done / not done) instead of + and −.
    /// </summary>
    public static bool IsToggle(Activity tracker, TrackerValue value) =>
        tracker.Kind == ActivityKind.Check && value.Goal is null && value.Limit is null;
}
