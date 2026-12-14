using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>When events come (#248), and their to-dos in Today.</summary>
public static class EventCalendar
{
    /// <summary>Whether <paramref name="ev"/> is on <paramref name="day"/>: its day, or a day it comes back.</summary>
    public static bool OccursOn(CalendarEvent ev, DateOnly day)
    {
        if (day < ev.Date)
        {
            return false;
        }

        return ev.Repeat switch
        {
            EventRepeat.EveryWeek or EventRepeat.EveryDays => (day.DayNumber - ev.Date.DayNumber) % 7 == 0,
            EventRepeat.EveryMonth => day.Day == Math.Min(ev.Date.Day, DateTime.DaysInMonth(day.Year, day.Month)),
            EventRepeat.EveryYear => day.Month == ev.Date.Month
                && day.Day == Math.Min(ev.Date.Day, DateTime.DaysInMonth(day.Year, day.Month)), // 29 Feb: the 28th
            _ => day == ev.Date,
        };
    }

    /// <summary>The days <paramref name="ev"/> is on, from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static IEnumerable<DateOnly> Occurrences(CalendarEvent ev, DateOnly from, DateOnly to)
    {
        for (var day = from < ev.Date ? ev.Date : from; day <= to; day = day.AddDays(1))
        {
            if (OccursOn(ev, day))
            {
                yield return day;
            }
        }
    }

    /// <summary>The events on <paramref name="day"/>, by time (whole-day ones first).</summary>
    public static IReadOnlyList<CalendarEvent> On(IEnumerable<CalendarEvent> events, DateOnly day) =>
        events.Where(e => OccursOn(e, day)).OrderBy(e => e.Time ?? TimeOnly.MinValue).ThenBy(e => e.Title).ToList();

    /// <summary>
    /// The id of a to-do's item for the event on <paramref name="eventDate"/>: the same on every device, so two devices
    /// adding it give one item once synced.
    /// </summary>
    /// <remarks>The to-do's id with the day mixed into its first bytes (no hashing: MD5 isn't in the browser).</remarks>
    public static Guid ItemId(Guid todoId, DateOnly eventDate)
    {
        var bytes = todoId.ToByteArray();
        var day = BitConverter.GetBytes(eventDate.DayNumber);
        for (var i = 0; i < day.Length; i++)
        {
            bytes[i] ^= day[i];
        }

        return new Guid(bytes);
    }

    /// <summary>
    /// Brings the events' to-dos into the items once their day has come, and takes away the open ones whose event, day
    /// or to-do is gone, and renames them as their to-do. True when something changed.
    /// </summary>
    public static bool Update(TrackerData data, DateOnly today, DateTime now)
    {
        var changed = false;
        var events = data.Events.ToDictionary(e => e.Id);

        // Open items of an event no longer there (deleted, moved, its to-do removed): gone.
        changed |= data.Tasks.RemoveAll(t => t is { EventId: { } id, EventDate: { } date, IsDone: false }
            && !(events.TryGetValue(id, out var ev) && OccursOn(ev, date) && ev.Todos.Any(d => ItemId(d.Id, date) == t.Id))) > 0;

        var byId = data.Tasks.ToDictionary(t => t.Id);
        foreach (var ev in data.Events)
        {
            var reach = ev.Todos.Count == 0 ? 0 : ev.Todos.Max(t => Math.Clamp(t.DaysBefore, 0, CalendarEvent.MaxDaysBefore));
            foreach (var date in Occurrences(ev, today, today.AddDays(reach)))
            {
                foreach (var todo in ev.Todos)
                {
                    var due = date.AddDays(-Math.Clamp(todo.DaysBefore, 0, CalendarEvent.MaxDaysBefore));
                    var id = ItemId(todo.Id, date);
                    if (byId.TryGetValue(id, out var item))
                    {
                        if (!item.IsDone && (item.Title != todo.Title || item.DueDate != due))
                        {
                            item.Title = todo.Title;
                            item.DueDate = due;
                            changed = true;
                        }
                    }
                    else if (due <= today)
                    {
                        var task = new TaskItem
                        {
                            Id = id, Title = todo.Title, ListId = ev.Id, EventId = ev.Id, EventDate = date, DueDate = due, CreatedAt = now,
                        };
                        data.Tasks.Add(task);
                        byId[id] = task;
                        changed = true;
                    }
                }
            }
        }

        return changed;
    }

    /// <summary>Days left before the event of an item: 0 on its day; null for an item of no event.</summary>
    public static int? DaysLeft(TaskItem item, DateOnly today) =>
        item.EventDate is { } date ? date.DayNumber - today.DayNumber : null;

    /// <summary>
    /// The next event from <paramref name="now"/> (#346), within <paramref name="days"/> days: today's not over yet (a
    /// whole-day one lasts the day, a timed one until its end, else its start), then the coming days'.
    /// </summary>
    public static (CalendarEvent Event, DateOnly Date)? Next(IEnumerable<CalendarEvent> events, DateTime now, int days = 60)
    {
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);
        var list = events.ToList();
        for (var day = today; day <= today.AddDays(days); day = day.AddDays(1))
        {
            var next = On(list, day).FirstOrDefault(e => day > today || (e.EndTime ?? e.Time ?? TimeOnly.MaxValue) >= time);
            if (next is not null)
            {
                return (next, day);
            }
        }

        return null;
    }
}
