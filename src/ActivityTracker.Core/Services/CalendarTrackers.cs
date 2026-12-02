using System.Globalization;
using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// A tracker's value of a day as the calendar shows it (#101): a color, how strongly to apply it and a short text.
/// </summary>
/// <param name="Color">The level's color (scale with <see cref="Activity.UseScaleColors"/>), else the tracker's color.</param>
/// <param name="Strength">
/// From 0 to 1: 1 for a level, a check, a quantity without a target or a reached target; less on the way to the daily
/// goal or limit, never below <see cref="CalendarTrackers.MinStrength"/> so that a logged day always shows.
/// </param>
/// <param name="Text">A few characters: "5", "5/8", "✓", "2/3", or empty for a level (its color says it).</param>
public sealed record CalendarMark(string Color, double Strength, string Text);

/// <summary>How trackers show on the calendar: a mark per tracker and day, and the tint of the background tracker.</summary>
public static class CalendarTrackers
{
    /// <summary>The weakest tint of a day with a value, so that a first glass of water still shows.</summary>
    public const double MinStrength = 0.35;

    /// <summary>The tracker's mark for a day, null when nothing is logged.</summary>
    public static CalendarMark? Mark(Activity tracker, TrackerValue value)
    {
        if (value.IsEmpty)
        {
            return null;
        }

        var color = ColorOf(tracker, value);
        if (tracker.Kind == ActivityKind.Scale)
        {
            return value.Level is null ? null : new CalendarMark(color, 1, "");
        }

        var target = value.Goal ?? value.Limit;
        var strength = target is > 0 ? MinStrength + ((1 - MinStrength) * Math.Min(1, value.Total / target.Value)) : 1;
        var total = Format(value.Total);
        var text = target is { } t ? $"{total}/{Format(t)}"
            : tracker.Kind == ActivityKind.Check ? (value.Total > 1 ? $"×{total}" : "✓")
            : total;
        return new CalendarMark(color, Math.Round(strength, 2), text);
    }

    /// <summary>
    /// The value in a tracker's placeholder of the week view (#115), for a check or a quantity: "✓" for a check done once,
    /// else the day's number ("3", "1.5"); empty when nothing is logged. A scale shows its level instead.
    /// </summary>
    public static string ChipText(Activity tracker, TrackerValue value) =>
        value.IsEmpty || tracker.Kind == ActivityKind.Scale ? ""
        : tracker.Kind == ActivityKind.Check && value.Total <= 1 ? "✓"
        : Format(value.Total);

    /// <summary>
    /// A tracker can be changed on <paramref name="day"/> from the calendar's day panel: not in the future, and no further
    /// back than its <see cref="Activity.EditableDays"/> ("Retroactive").
    /// </summary>
    public static bool IsEditable(Activity tracker, DateOnly day, DateOnly today) =>
        day <= today && day >= today.AddDays(-Math.Max(0, tracker.EditableDays));

    private static string ColorOf(Activity tracker, TrackerValue value) =>
        tracker.UseScaleColors && value.Level is { } level && EntryAppearance.IsHexColor(level.Color) ? level.Color : tracker.Color;

    private static string Format(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
