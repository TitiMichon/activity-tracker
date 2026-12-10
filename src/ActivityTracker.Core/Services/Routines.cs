using System.Globalization;
using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>A care of a routine with where it is.</summary>
public sealed record CarePlace(TodoList List, RoutineItem Item, RoutineCare Care);

/// <summary>
/// The routines (#291): when each care is next due, and their to-dos, brought into the items once due (they show in
/// Today until checked, like any item with a date).
/// </summary>
public static class Routines
{
    /// <summary>Every care of every routine.</summary>
    public static IEnumerable<CarePlace> Cares(TrackerData data) =>
        from list in data.Lists
        where list.Routine is not null
        from item in list.Routine!
        from care in item.Cares
        select new CarePlace(list, item, care);

    public static CarePlace? Find(TrackerData data, Guid careId) => Cares(data).FirstOrDefault(c => c.Care.Id == careId);

    /// <summary>"Water · Begonia": the title of a care's to-do.</summary>
    public static string Title(RoutineItem item, RoutineCare care) => $"{care.Name} · {item.Name}";

    /// <summary>The last day the care was done; null when never.</summary>
    public static DateOnly? LastDone(IEnumerable<TaskItem> tasks, Guid careId) =>
        tasks.Where(t => t.CareId == careId && t.DoneAt is not null)
            .Select(t => (DateOnly?)DateOnly.FromDateTime(t.DoneAt!.Value))
            .Max();

    /// <summary>
    /// The day the care is next due: its start until it's done once; then N days, weeks or months after it was last done,
    /// or the next of its days of the month.
    /// </summary>
    public static DateOnly NextDue(RoutineCare care, DateOnly? lastDone)
    {
        if (lastDone is not { } last)
        {
            return care.Repeat == CareRepeat.DaysOfMonth ? NextDayOfMonth(care, care.StartDate.AddDays(-1)) : care.StartDate;
        }

        var every = Math.Clamp(care.Every, 1, RoutineCare.MaxEvery);
        return care.Repeat switch
        {
            CareRepeat.EveryWeeks => last.AddDays(7 * every),
            CareRepeat.EveryMonths => last.AddMonths(every),
            CareRepeat.DaysOfMonth => NextDayOfMonth(care, last),
            _ => last.AddDays(every),
        };
    }

    /// <summary>The first of the care's days of the month after <paramref name="after"/>.</summary>
    private static DateOnly NextDayOfMonth(RoutineCare care, DateOnly after)
    {
        var days = (care.Days ?? []).Where(d => d is >= 1 and <= 31).Distinct().Order().ToList();
        if (days.Count == 0)
        {
            days = [1];
        }

        var month = new DateOnly(after.Year, after.Month, 1);
        for (var i = 0; i < 3; i++, month = month.AddMonths(1))
        {
            var last = DateTime.DaysInMonth(month.Year, month.Month);
            foreach (var day in days)
            {
                var date = new DateOnly(month.Year, month.Month, Math.Min(day, last));
                if (date > after)
                {
                    return date;
                }
            }
        }

        return after.AddDays(1); // never reached: every month has a first day
    }

    /// <summary>
    /// The days in <paramref name="from"/>..<paramref name="to"/> a care will be due (#298): <paramref name="next"/>, then
    /// each next round as if done on its day.
    /// </summary>
    public static IEnumerable<DateOnly> Planned(RoutineCare care, DateOnly next, DateOnly from, DateOnly to)
    {
        for (var day = next; day <= to; day = NextDue(care, day))
        {
            if (day >= from)
            {
                yield return day;
            }
        }
    }

    /// <summary>"every 14 days", "every month", "on the 1st and 15th".</summary>
    public static string Describe(RoutineCare care)
    {
        var every = Math.Clamp(care.Every, 1, RoutineCare.MaxEvery);
        return care.Repeat switch
        {
            CareRepeat.EveryWeeks => every == 1 ? "every week" : $"every {every} weeks",
            CareRepeat.EveryMonths => every == 1 ? "every month" : $"every {every} months",
            CareRepeat.DaysOfMonth => "on the " + Join((care.Days ?? [1]).Order().Select(Ordinal).ToList()),
            _ => every == 1 ? "every day" : $"every {every} days",
        };
    }

    /// <summary>"done 3 d ago", "done today", "never done".</summary>
    public static string LastDoneText(DateOnly? last, DateOnly today) => last is not { } day ? "never done"
        : day == today ? "done today"
        : day == today.AddDays(-1) ? "done yesterday"
        : $"done {today.DayNumber - day.DayNumber} d ago";

    /// <summary>"today", "in 3 d", "2 d late".</summary>
    public static string NextText(DateOnly next, DateOnly today) =>
        next == today ? "today"
        : next > today ? next == today.AddDays(1) ? "tomorrow" : $"in {next.DayNumber - today.DayNumber} d"
        : $"{today.DayNumber - next.DayNumber} d late";

    /// <summary>
    /// Brings the cares' to-dos into the items once due (one open at a time per care), renames the open ones as their
    /// care, and takes away the open ones whose care is gone. True when something changed.
    /// </summary>
    public static bool Update(TrackerData data, DateOnly today, DateTime now)
    {
        var cares = Cares(data).ToDictionary(c => c.Care.Id);
        var changed = data.Tasks.RemoveAll(t => t is { CareId: { } id, IsDone: false } && !cares.ContainsKey(id)) > 0;
        var items = data.Lists.Where(l => l.Routine is not null).SelectMany(l => l.Routine!).Select(i => i.Id).ToHashSet();
        changed |= data.Tasks.RemoveAll(t => t is { RoutineItemId: { } item, IsDone: false } && !items.Contains(item)) > 0; // its element is gone (#296)

        foreach (var (list, item, care) in cares.Values)
        {
            var title = Title(item, care);
            var open = data.Tasks.FirstOrDefault(t => t.CareId == care.Id && !t.IsDone);
            if (open is not null)
            {
                if (open.Title != title || open.ListId != list.Id)
                {
                    open.Title = title;
                    open.ListId = list.Id;
                    changed = true;
                }

                continue;
            }

            var due = NextDue(care, LastDone(data.Tasks, care.Id));
            if (due <= today)
            {
                data.Tasks.Add(new TaskItem { Title = title, ListId = list.Id, CareId = care.Id, DueDate = due, CreatedAt = now });
                changed = true;
            }
        }

        return changed;
    }

    private static string Ordinal(int day) => day.ToString(CultureInfo.InvariantCulture) + (day % 100 is 11 or 12 or 13 ? "th"
        : (day % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    private static string Join(IReadOnlyList<string> parts) =>
        parts.Count <= 1 ? string.Concat(parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
}
