using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>How a tracker's day looks in the Track tab's week view (#99, #131).</summary>
public enum TrackerDayState
{
    /// <summary>Nothing logged (or a day to come, or before the tracker started): transparent.</summary>
    Empty,

    /// <summary>Checked, or something logged on a quantity without a daily goal or limit: full color.</summary>
    Done,

    /// <summary>On the way to the daily goal or limit: the color, as strong as <see cref="TrackerDay.Progress"/>.</summary>
    Progress,

    /// <summary>The daily goal is reached: full color and a small check.</summary>
    Met,

    /// <summary>The daily limit is reached (or passed): full color and a small cross.</summary>
    LimitReached,

    /// <summary>A scale's level: its color (<see cref="TrackerDay.Color"/>).</summary>
    Level,
}

/// <param name="Color">The color to show: the tracker's, or the level's for a scale.</param>
/// <param name="Progress">0 to 1: the share of the daily goal or limit reached (1 when done, met or reached).</param>
public sealed record TrackerDay(DateOnly Date, TrackerDayState State, string Color, double Progress, TrackerValue Value);

public static class TrackerWeek
{
    /// <summary>The seven days of the week containing <paramref name="date"/>.</summary>
    public static IReadOnlyList<DateOnly> Days(DateOnly date, DayOfWeek firstDay)
    {
        var start = CalendarMath.StartOfWeek(date, firstDay);
        return Enumerable.Range(0, 7).Select(start.AddDays).ToList();
    }

    /// <summary>
    /// Judges a tracker's day (#131).
    /// <list type="bullet">
    /// <item>Check: transparent, or full color once checked.</item>
    /// <item>Scale: the color of the level picked that day, transparent when none (there is no default level).</item>
    /// <item>Quantity: as strong as the share of its daily goal, with a check once reached; with a daily limit instead, as
    /// strong as the share of the limit, with a cross once reached; with neither, full color when something is logged.</item>
    /// </list>
    /// Days to come stay empty, and so do days before the tracker started when nothing was logged.
    /// </summary>
    /// <param name="value">The tracker's value on <paramref name="date"/> (<c>TrackerService.TrackerValueOn</c>).</param>
    public static TrackerDay Day(Activity tracker, TrackerValue value, DateOnly date, DateOnly today)
    {
        TrackerDay Make(TrackerDayState state, double progress = 1, string? color = null) =>
            new(date, state, color ?? tracker.Color, progress, value);

        if (date > today || value.IsEmpty)
        {
            return Make(TrackerDayState.Empty, 0);
        }

        switch (tracker.Kind)
        {
            case ActivityKind.Scale:
                return value.Level is null ? Make(TrackerDayState.Empty, 0) : Make(TrackerDayState.Level, 1, TrackerDisplay.Color(tracker, value));
            case ActivityKind.Check:
                return Make(TrackerDayState.Done);
        }

        if (value.Goal is { } goal and > 0)
        {
            return value.GoalReached ? Make(TrackerDayState.Met) : Make(TrackerDayState.Progress, Share(goal));
        }

        if (value.Limit is { } limit and > 0)
        {
            return value.LimitReached ? Make(TrackerDayState.LimitReached) : Make(TrackerDayState.Progress, Share(limit));
        }

        return Make(TrackerDayState.Done);

        double Share(double target) => Math.Clamp(value.Total / target, 0, 1);
    }

    /// <summary>
    /// The square's opacity, in percent: the progress from a fifth (so a first step shows) to full; 0 when empty.
    /// </summary>
    public static int Opacity(TrackerDay day) => day.State switch
    {
        TrackerDayState.Empty => 0,
        TrackerDayState.Progress => (int)Math.Round(20 + (80 * day.Progress)),
        _ => 100,
    };
}
