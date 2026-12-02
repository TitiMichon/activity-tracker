using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <param name="Level">0 (nothing) to 4 (max intensity).</param>
/// <param name="Color">
/// Cell color: the color of the day's last entry (its custom color, else its option's color, else the activity's).
/// Null for the "all activities" heatmap.
/// </param>
/// <param name="InRange">False for padding cells outside the requested range.</param>
/// <param name="OverLimit">For an "at most" goal: the limit was exceeded that day (shown as a warning).</param>
/// <param name="Intensity">
/// A Quantity tracker's day (#126): how strong its color is, from 0 to 1 (see <see cref="HeatmapScale"/>); null when
/// <paramref name="Level"/> says it.
/// </param>
public sealed record HeatmapCell(DateOnly Date, double Value, int Level, string? Color, bool InRange, int EntryCount, bool OverLimit = false, double? Intensity = null);

/// <param name="IsLimit">
/// The activity has an "at most" goal: the level tells how well the day stayed within the limit
/// (4 = nothing logged, 1 = right at the limit) and days over it are flagged with <see cref="HeatmapCell.OverLimit"/>.
/// </param>
public sealed record Heatmap(DateOnly From, DateOnly To, IReadOnlyList<HeatmapCell[]> Weeks, double Max, bool IsLimit = false)
{
    public IEnumerable<HeatmapCell> Cells => Weeks.SelectMany(w => w).Where(c => c.InRange);

    public int ActiveDays => Cells.Count(c => c.EntryCount > 0);

    public int TotalEntries => Cells.Sum(c => c.EntryCount);
}

/// <summary>Builds a GitHub-style heatmap: one column per week, one row per weekday. The colors follow <see cref="HeatmapScale"/>.</summary>
public static class HeatmapBuilder
{
    public const int MaxLevel = 4;

    /// <param name="activity">Null means "all activities" (value = number of entries).</param>
    /// <param name="today">With an "at most" goal, days after it are not judged yet (left empty).</param>
    public static Heatmap Build(Activity? activity, IEnumerable<Entry> entries, DateOnly from, DateOnly to, DayOfWeek firstDay, DateOnly? today = null)
    {
        entries = entries as IReadOnlyCollection<Entry> ?? entries.ToList();
        var limit = activity is { IsTracker: false, Goal: { IsLimit: true }, Kind: not ActivityKind.Scale }
            ? GoalCalculator.LimitDays(activity, entries, from, today is { } t && t < to ? t : to, firstDay).ToDictionary(d => d.Date)
            : null;
        var byDay = entries
            .Where(e => activity is null || e.ActivityId == activity.Id)
            .Where(e => e.Date >= from && e.Date <= to)
            .GroupBy(e => e.Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        var values = byDay.ToDictionary(kv => kv.Key, kv => DayValue(activity, kv.Value));
        var max = values.Count == 0 ? 0 : values.Values.Max();

        var weeks = new List<HeatmapCell[]>();
        for (var start = CalendarMath.StartOfWeek(from, firstDay); start <= to; start = start.AddDays(7))
        {
            weeks.Add(Enumerable.Range(0, 7).Select(i =>
            {
                var date = start.AddDays(i);
                var inRange = date >= from && date <= to;
                var dayEntries = byDay.GetValueOrDefault(date);
                var value = values.GetValueOrDefault(date);
                var color = activity is null ? null : DayColor(activity, dayEntries);
                var judged = limit?.GetValueOrDefault(date);
                var count = inRange ? dayEntries?.Count ?? 0 : 0;
                var level = limit is not null ? (judged is null ? 0 : LimitLevel(judged, activity!.Goal!.Target))
                    : activity is not null ? HeatmapScale.Level(activity, value, dayEntries?.Count ?? 0, max)
                    : Level(value, max);
                var over = inRange && judged is { Within: false };
                var intensity = inRange ? HeatmapScale.CellIntensity(activity, value, count, max) : null;
                return new HeatmapCell(date, value, inRange ? level : 0, color, inRange, count, over, intensity);
            }).ToArray());
        }

        return new Heatmap(from, to, weeks, max, limit is not null);
    }

    /// <summary>
    /// Level of a day judged against an "at most" goal: the further under the limit, the stronger
    /// (4 when nothing was logged, 1 right at the limit); a day over the limit is at full strength (and flagged).
    /// </summary>
    public static int LimitLevel(LimitDay day, double target)
    {
        if (!day.Within || day.SoFar <= 0)
        {
            return MaxLevel;
        }

        var left = target <= 0 ? 0 : 1 - (day.SoFar / target);
        return Math.Clamp((int)Math.Ceiling(left * MaxLevel), 1, MaxLevel);
    }

    /// <summary>
    /// Value of a day: entry count (all activities / Check), sum of values (Quantity),
    /// or average option score (Scale).
    /// </summary>
    public static double DayValue(Activity? activity, IReadOnlyCollection<Entry> dayEntries)
    {
        if (dayEntries.Count == 0)
        {
            return 0;
        }

        return activity?.Kind switch
        {
            ActivityKind.Quantity => dayEntries.Sum(e => e.Value ?? 0),
            ActivityKind.Scale => dayEntries.Average(e => activity.FindOption(e.OptionId)?.Score ?? 0),
            _ => dayEntries.Count,
        };
    }

    public static int Level(double value, double max)
    {
        if (value <= 0 || max <= 0)
        {
            return 0;
        }

        return Math.Clamp((int)Math.Ceiling(value / max * MaxLevel), 1, MaxLevel);
    }

    /// <summary>Color chosen on a day: the one of the latest entry, so a custom per-entry color wins.</summary>
    public static string DayColor(Activity activity, IReadOnlyCollection<Entry>? dayEntries) =>
        dayEntries is { Count: > 0 }
            ? EntryAppearance.Color(activity, dayEntries.MaxBy(e => e.Timestamp)!)
            : activity.Color;

    public static ActivityOption? ClosestOption(Activity activity, double score) =>
        activity.Options.OrderBy(o => Math.Abs(o.Score - score)).FirstOrDefault();
}
