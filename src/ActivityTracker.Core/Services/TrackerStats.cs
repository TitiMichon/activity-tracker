using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The periods of the stats: this week, this month and since the start (the Activities tab's stats, #100, #119), or
/// <see cref="Custom"/> days (the month or the year shown by the Track tab's heatmap, #131).
/// </summary>
public enum StatsPeriod
{
    Week,
    Month,
    Lifetime,
    Custom,
}

/// <summary>A tracker or an activity over a period, up to today.</summary>
/// <param name="From">The first day counted: the range's, or the tracker's first day when later.</param>
/// <param name="To">The last day counted: the range's, or today when earlier.</param>
/// <param name="Days">Days from <paramref name="From"/> to <paramref name="To"/>; 0 when the range is all before the
/// tracker or all to come.</param>
/// <param name="DaysLogged">Days with at least one entry: for a Check tracker, the days done.</param>
/// <param name="Total">Sum of the values (Quantity), or the number of entries.</param>
/// <param name="Dominant">Scale: the level picked on the most days (the higher one on a tie).</param>
/// <param name="Average">Scale: the average score of the days logged.</param>
/// <param name="AverageLevel">Scale: the level closest to <paramref name="Average"/>.</param>
public sealed record TrackerPeriodStats(
    StatsPeriod Period, DateOnly From, DateOnly To, int Days, int DaysLogged, int Entries, double Total,
    ActivityOption? Dominant = null, double? Average = null, ActivityOption? AverageLevel = null)
{
    /// <summary>The total per day counted, null without any day.</summary>
    public double? PerDay => Days == 0 ? null : Total / Days;
}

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

    /// <summary>The days of the month containing <paramref name="date"/>.</summary>
    public static (DateOnly From, DateOnly To) MonthRange(DateOnly date) => (CalendarMath.StartOfMonth(date), CalendarMath.EndOfMonth(date));

    /// <summary>The days of a year.</summary>
    public static (DateOnly From, DateOnly To) YearRange(int year) => (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

    /// <summary>
    /// The days of <paramref name="from"/> – <paramref name="to"/> that count: not before <paramref name="first"/> (the
    /// tracker's first day) and not after today. To is before From when none does.
    /// </summary>
    public static (DateOnly From, DateOnly To) Clamp(DateOnly from, DateOnly to, DateOnly first, DateOnly today) =>
        (from < first ? first : from, to > today ? today : to);

    /// <summary>This week, this month or since the start, up to today.</summary>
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

    /// <summary>The stats of this week, this month or since the start (<see cref="Range"/>).</summary>
    public static TrackerPeriodStats For(Activity tracker, IEnumerable<Entry> entries, StatsPeriod period, DateOnly today, DayOfWeek firstDay)
    {
        var mine = entries.Where(e => e.ActivityId == tracker.Id).ToList();
        var (from, to) = Range(period, FirstDay(tracker, mine), today, firstDay);
        return For(tracker, mine, from, to, today) with { Period = period };
    }

    /// <summary>This week, this month and since the start.</summary>
    public static IReadOnlyList<TrackerPeriodStats> All(Activity tracker, IEnumerable<Entry> entries, DateOnly today, DayOfWeek firstDay)
    {
        var list = entries as IReadOnlyCollection<Entry> ?? entries.ToList();
        return [.. new[] { StatsPeriod.Week, StatsPeriod.Month, StatsPeriod.Lifetime }.Select(p => For(tracker, list, p, today, firstDay))];
    }

    /// <summary>
    /// The stats of a tracker from <paramref name="from"/> to <paramref name="to"/> (#131), counting only its days so far:
    /// from its first day (<see cref="FirstDay"/>) up to today.
    /// </summary>
    public static TrackerPeriodStats For(Activity tracker, IEnumerable<Entry> entries, DateOnly from, DateOnly to, DateOnly today)
    {
        var mine = entries.Where(e => e.ActivityId == tracker.Id).ToList();
        (from, to) = Clamp(from, to, FirstDay(tracker, mine), today);
        var inRange = mine.Where(e => e.Date >= from && e.Date <= to).ToList();
        var days = Math.Max(0, to.DayNumber - from.DayNumber + 1);
        var byDay = inRange.GroupBy(e => e.Date).ToList();
        var total = tracker.Kind == ActivityKind.Quantity ? inRange.Sum(e => e.Value ?? 0) : inRange.Count;
        var stats = new TrackerPeriodStats(StatsPeriod.Custom, from, to, days, byDay.Count, inRange.Count, total);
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
    /// The podium of a scale from <paramref name="from"/> to <paramref name="to"/>, up to today (#112): its most common
    /// levels, at most three, the one picked on the most days first (the higher one on a tie). Empty for other kinds, or
    /// when nothing is logged.
    /// </summary>
    public static IReadOnlyList<PodiumPlace> Podium(Activity tracker, IEnumerable<Entry> entries, DateOnly from, DateOnly to, DateOnly today)
    {
        if (tracker.Kind != ActivityKind.Scale)
        {
            return [];
        }

        if (to > today)
        {
            to = today;
        }

        var levels = DayLevels(tracker, entries.Where(e => e.ActivityId == tracker.Id && e.Date >= from && e.Date <= to));
        return [.. Ranked(levels).Take(3).Select((r, i) => new PodiumPlace(i + 1, r.Level, r.Days))];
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

    /// <summary>The day heatmap of the month containing <paramref name="date"/>.</summary>
    public static Heatmap Month(Activity tracker, IEnumerable<Entry> entries, DateOnly date, DayOfWeek firstDay, DateOnly today) =>
        HeatmapBuilder.Build(tracker, entries, CalendarMath.StartOfMonth(date), CalendarMath.EndOfMonth(date), firstDay, today);

    /// <summary>The day heatmap of a year.</summary>
    public static Heatmap Year(Activity tracker, IEnumerable<Entry> entries, int year, DayOfWeek firstDay, DateOnly today) =>
        HeatmapBuilder.Build(tracker, entries, new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), firstDay, today);
}
