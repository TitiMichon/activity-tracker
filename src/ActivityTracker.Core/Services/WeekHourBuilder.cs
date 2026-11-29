using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <param name="Level">0 (nothing) to <see cref="HeatmapBuilder.MaxLevel"/>, relative to the busiest slot.</param>
public sealed record WeekHourCell(DayOfWeek Day, int Hour, int Count, int Level);

/// <param name="Days">One row per weekday, in the order of the first day of the week; 24 cells (hours 0 to 23) each.</param>
/// <param name="Untimed">Entries left out of the grid because they have no time of day (see <see cref="WeekHourBuilder.HasTime"/>).</param>
public sealed record WeekHourMap(DateOnly From, DateOnly To, IReadOnlyList<WeekHourCell[]> Days, int Max, int Untimed)
{
    public IEnumerable<WeekHourCell> Cells => Days.SelectMany(d => d);

    /// <summary>Entries placed in the grid (with a time of day).</summary>
    public int TotalEntries => Cells.Sum(c => c.Count);

    /// <summary>The busiest slot (first one in week order on a tie), or null when nothing is logged.</summary>
    public WeekHourCell? Peak => Max == 0 ? null : Cells.First(c => c.Count == Max);

    /// <summary>The weekday with the most entries (first one in week order on a tie), or null when nothing is logged.</summary>
    public DayOfWeek? BusiestDay => Max == 0 ? null : Days.MaxBy(d => d.Sum(c => c.Count))![0].Day;
}

/// <summary>
/// Builds a weekday × hour grid ("when do things happen"): the number of entries logged in each hour of each weekday.
/// It only counts entries: a Quantity's value, a Scale's option or an "at most" goal do not change the count.
/// </summary>
public static class WeekHourBuilder
{
    public const int Hours = 24;

    /// <param name="activity">Null means "all activities".</param>
    public static WeekHourMap Build(Activity? activity, IEnumerable<Entry> entries, DateOnly from, DateOnly to, DayOfWeek firstDay)
    {
        var counts = new int[7, Hours];
        var untimed = 0;
        foreach (var e in entries)
        {
            if ((activity is not null && e.ActivityId != activity.Id) || e.Date < from || e.Date > to)
            {
                continue;
            }

            if (!HasTime(e))
            {
                untimed++;
                continue;
            }

            counts[(int)e.Timestamp.DayOfWeek, e.Timestamp.Hour]++;
        }

        var max = 0;
        foreach (var c in counts)
        {
            max = Math.Max(max, c);
        }

        var days = ScheduleCalculator.OrderedWeek(firstDay)
            .Select(day => Enumerable.Range(0, Hours)
                .Select(h => new WeekHourCell(day, h, counts[(int)day, h], HeatmapBuilder.Level(counts[(int)day, h], max)))
                .ToArray())
            .ToList();

        return new WeekHourMap(from, to, days, max, untimed);
    }

    /// <summary>
    /// Whether an entry has a meaningful time of day. Entries always store a date and time, but one at exactly
    /// midnight (00:00:00) is taken as a date without a time (e.g. imported or typed without a time):
    /// it would otherwise pile up in the 00:00 column. Entries logged from the app carry the time they were logged.
    /// </summary>
    public static bool HasTime(Entry entry) => entry.Timestamp.TimeOfDay != TimeSpan.Zero;

    /// <summary>"Tue 19:00–20:00".</summary>
    public static string SlotLabel(WeekHourCell cell) =>
        $"{cell.Day.ToString()[..3]} {cell.Hour:00}:00–{(cell.Hour + 1) % Hours:00}:00";
}
