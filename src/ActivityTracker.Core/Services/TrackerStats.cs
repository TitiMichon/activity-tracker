using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>The periods of the Track tab's stats (#100): this week, this month, and since the tracker started.</summary>
public enum StatsPeriod
{
    Week,
    Month,
    Lifetime,
}

/// <summary>A tracker over a period up to today.</summary>
/// <param name="Days">Days in the period, up to today and from the tracker's start (or its first entry, if earlier).</param>
/// <param name="DaysLogged">Days with at least one entry: for a Check tracker, the days done.</param>
/// <param name="Total">Sum of the values (Quantity), or the number of entries.</param>
/// <param name="Dominant">Scale: the level picked on the most days (the higher one on a tie).</param>
/// <param name="Average">Scale: the average score of the days logged.</param>
/// <param name="AverageLevel">Scale: the level closest to <paramref name="Average"/>.</param>
public sealed record TrackerPeriodStats(
    StatsPeriod Period, DateOnly From, DateOnly To, int Days, int DaysLogged, int Entries, double Total,
    ActivityOption? Dominant = null, double? Average = null, ActivityOption? AverageLevel = null);

/// <summary>A level of a scale on the podium of a period (#112).</summary>
/// <param name="Place">1 for the most common level, then 2 and 3.</param>
/// <param name="Days">Days it was the level of the day.</param>
public sealed record PodiumPlace(int Place, ActivityOption Level, int Days);

/// <summary>Stats and heatmaps of a tracker, for the Track tab's stats view (#100).</summary>
public static class TrackerStats
{
    /// <summary>The first day that counts: the tracker's start, or its first entry when logged before it.</summary>
    public static DateOnly FirstDay(Activity tracker, IEnumerable<Entry> entries)
    {
        var first = entries.Where(e => e.ActivityId == tracker.Id).Select(e => (DateOnly?)e.Date).Min();
        return first is { } f && f < tracker.StartDate ? f : tracker.StartDate;
    }

    public static (DateOnly From, DateOnly To) Range(StatsPeriod period, DateOnly first, DateOnly today, DayOfWeek firstDay)
    {
        var from = period switch
        {
            StatsPeriod.Week => CalendarMath.StartOfWeek(today, firstDay),
            StatsPeriod.Month => CalendarMath.StartOfMonth(today),
            _ => first,
        };
        return (from < first ? first : from, today);
    }

    public static TrackerPeriodStats For(Activity tracker, IEnumerable<Entry> entries, StatsPeriod period, DateOnly today, DayOfWeek firstDay)
    {
        var mine = entries.Where(e => e.ActivityId == tracker.Id).ToList();
        var (from, to) = Range(period, FirstDay(tracker, mine), today, firstDay);
        var inRange = mine.Where(e => e.Date >= from && e.Date <= to).ToList();
        var days = Math.Max(0, to.DayNumber - from.DayNumber + 1);
        var byDay = inRange.GroupBy(e => e.Date).ToList();
        var total = tracker.Kind == ActivityKind.Quantity ? inRange.Sum(e => e.Value ?? 0) : inRange.Count;
        var stats = new TrackerPeriodStats(period, from, to, days, byDay.Count, inRange.Count, total);
        if (tracker.Kind != ActivityKind.Scale)
        {
            return stats;
        }

        var levels = DayLevels(tracker, inRange);
        if (levels.Count == 0)
        {
            return stats;
        }

        var dominant = Ranked(levels).First().Level;
        var average = levels.Average(o => o.Score);
        return stats with { Dominant = dominant, Average = average, AverageLevel = HeatmapBuilder.ClosestOption(tracker, average) };
    }

    /// <summary>
    /// The podium of a scale over a period up to today (#112): its most common levels, at most three, the one picked on
    /// the most days first (the higher one on a tie). Empty for other kinds, or when nothing is logged.
    /// </summary>
    public static IReadOnlyList<PodiumPlace> Podium(Activity tracker, IEnumerable<Entry> entries, StatsPeriod period, DateOnly today, DayOfWeek firstDay)
    {
        if (tracker.Kind != ActivityKind.Scale)
        {
            return [];
        }

        var mine = entries.Where(e => e.ActivityId == tracker.Id).ToList();
        var (from, to) = Range(period, FirstDay(tracker, mine), today, firstDay);
        return [.. Ranked(DayLevels(tracker, mine.Where(e => e.Date >= from && e.Date <= to))).Take(3).Select((r, i) => new PodiumPlace(i + 1, r.Level, r.Days))];
    }

    /// <summary>The level of each day logged: the last one picked that day.</summary>
    private static List<ActivityOption> DayLevels(Activity tracker, IEnumerable<Entry> entries) =>
        [.. entries.GroupBy(e => e.Date)
            .Select(d => tracker.FindOption(d.MaxBy(e => e.Timestamp)!.OptionId))
            .OfType<ActivityOption>()];

    /// <summary>The levels by number of days, the higher one first on a tie.</summary>
    private static IEnumerable<(ActivityOption Level, int Days)> Ranked(IEnumerable<ActivityOption> levels) =>
        levels.GroupBy(o => o.Id)
            .Select(g => (Level: g.First(), Days: g.Count()))
            .OrderByDescending(r => r.Days).ThenByDescending(r => r.Level.Score);

    public static IReadOnlyList<TrackerPeriodStats> All(Activity tracker, IEnumerable<Entry> entries, DateOnly today, DayOfWeek firstDay)
    {
        var list = entries as IReadOnlyCollection<Entry> ?? entries.ToList();
        return [.. Enum.GetValues<StatsPeriod>().Select(p => For(tracker, list, p, today, firstDay))];
    }

    /// <summary>The day heatmap of the month containing <paramref name="date"/>.</summary>
    public static Heatmap Month(Activity tracker, IEnumerable<Entry> entries, DateOnly date, DayOfWeek firstDay, DateOnly today) =>
        HeatmapBuilder.Build(tracker, entries, CalendarMath.StartOfMonth(date), CalendarMath.EndOfMonth(date), firstDay, today);

    /// <summary>The day heatmap of a year.</summary>
    public static Heatmap Year(Activity tracker, IEnumerable<Entry> entries, int year, DayOfWeek firstDay, DateOnly today) =>
        HeatmapBuilder.Build(tracker, entries, new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), firstDay, today);

    /// <summary>
    /// One cell per week of a year (the weeks starting in it), holding the week's average per day: the average score of
    /// the days logged for a scale (in the color of the closest level), else the total over the days of the week so far
    /// (entries for a Check tracker, the values for a Quantity one) divided by those days, as strong as that average
    /// (#126: full at every day done, or at the daily goal or limit). Weeks to come are out of range.
    /// </summary>
    public static IReadOnlyList<HeatmapCell> WeekAverages(Activity tracker, IEnumerable<Entry> entries, int year, DayOfWeek firstDay, DateOnly today)
    {
        var start = CalendarMath.StartOfWeek(new DateOnly(year, 1, 1), firstDay);
        if (start.Year < year)
        {
            start = start.AddDays(7);
        }

        var mine = entries.Where(e => e.ActivityId == tracker.Id && e.Date >= start && e.Date <= start.AddDays(7 * 53)).ToList();
        var weeks = new List<(DateOnly Start, double Value, int Count, string? Color, bool InRange)>();
        for (var week = start; week.Year == year; week = week.AddDays(7))
        {
            var end = week.AddDays(6) < today ? week.AddDays(6) : today;
            var inWeek = mine.Where(e => e.Date >= week && e.Date <= end).ToList();
            if (week > today)
            {
                weeks.Add((week, 0, 0, null, false));
                continue;
            }

            double value;
            string? color = null;
            if (tracker.Kind == ActivityKind.Scale)
            {
                var scores = inWeek.GroupBy(e => e.Date)
                    .Select(d => tracker.FindOption(d.MaxBy(e => e.Timestamp)!.OptionId))
                    .OfType<ActivityOption>()
                    .Select(o => o.Score)
                    .ToList();
                value = scores.Count == 0 ? 0 : scores.Average();
                color = scores.Count == 0 ? null : HeatmapBuilder.ClosestOption(tracker, value)?.Color;
            }
            else
            {
                var total = tracker.Kind == ActivityKind.Quantity ? inWeek.Sum(e => e.Value ?? 0) : inWeek.Count;
                value = total / (end.DayNumber - week.DayNumber + 1);
            }

            weeks.Add((week, value, inWeek.Count, color, true));
        }

        var max = weeks.Count == 0 ? 0 : weeks.Max(w => w.Value);
        return [.. weeks.Select(w =>
        {
            // As strong as the week (#126): a Check by its share of days done, a Quantity like its days (HeatmapScale).
            double? intensity = !w.InRange || w.Count == 0 || tracker.Kind == ActivityKind.Scale ? null
                : tracker.Kind == ActivityKind.Quantity ? HeatmapScale.Intensity(tracker, w.Value, max)
                : Math.Min(1, w.Value);
            var level = !w.InRange || w.Count == 0 ? 0
                : intensity is { } i ? Math.Clamp((int)Math.Ceiling(i * HeatmapBuilder.MaxLevel), 1, HeatmapBuilder.MaxLevel)
                : HeatmapBuilder.MaxLevel;
            return new HeatmapCell(w.Start, w.Value, level, w.Color ?? tracker.Color, w.InRange, w.Count, Intensity: intensity);
        })];
    }
}
