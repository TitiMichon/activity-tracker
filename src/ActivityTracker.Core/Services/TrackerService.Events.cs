using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Services;

/// <summary>The calendar's events (#248).</summary>
public sealed partial class TrackerService
{
    public IReadOnlyList<CalendarEvent> Events => _data.Events;

    public CalendarEvent? GetEvent(Guid id) => _data.Events.FirstOrDefault(e => e.Id == id);

    /// <summary>The events on <paramref name="day"/>, by time.</summary>
    public IReadOnlyList<CalendarEvent> EventsOn(DateOnly day) => EventCalendar.On(_data.Events, day);

    /// <summary>The event a to-do item is for (#248); null for any other item.</summary>
    public CalendarEvent? EventOf(TaskItem item) => item.EventId is { } id ? GetEvent(id) : null;

    /// <summary>Adds or replaces an event, and brings its to-dos whose day has come into Today.</summary>
    /// <exception cref="ArgumentException">The event is invalid.</exception>
    public async Task SaveEventAsync(CalendarEvent ev)
    {
        var clean = TrackerJson.Clone(ev);
        clean.Title = clean.Title.Trim();
        clean.Note = string.IsNullOrWhiteSpace(clean.Note) ? null : clean.Note.Trim();
        clean.Todos = clean.Todos.Where(t => !string.IsNullOrWhiteSpace(t.Title))
            .Select(t => new EventTodo { Id = t.Id, Title = t.Title.Trim(), DaysBefore = Math.Clamp(t.DaysBefore, 0, CalendarEvent.MaxDaysBefore) })
            .ToList();
        clean.EndTime = clean.Time is null ? null : clean.EndTime;
        clean.Days = clean.Repeat != EventRepeat.EveryDays ? []
            : clean.Days.Where(Enum.IsDefined).Distinct().Order().ToList() is { Count: > 0 } days ? days
            : [clean.Date.DayOfWeek];
        if (clean.Title.Length == 0)
        {
            throw new ArgumentException("An event needs a name.", nameof(ev));
        }

        if (clean.Title.Length > CalendarEvent.MaxTitleLength || clean.Note?.Length > CalendarEvent.MaxNoteLength
            || clean.Todos.Count > CalendarEvent.MaxTodos || clean.Todos.Any(t => t.Title.Length > TaskItem.MaxTitleLength))
        {
            throw new ArgumentException("The event is too long.", nameof(ev));
        }

        if (!EntryAppearance.IsHexColor(clean.Color))
        {
            clean.Color = CalendarEvent.DefaultColor;
        }

        var index = _data.Events.FindIndex(e => e.Id == clean.Id);
        if (index >= 0)
        {
            _data.Events[index] = clean;
        }
        else
        {
            _data.Events.Add(clean);
        }

        EventCalendar.Update(_data, Today, Now);
        await PersistAsync();
    }

    /// <summary>Deletes an event and its open to-dos; the ones done stay done.</summary>
    public async Task DeleteEventAsync(Guid id)
    {
        if (_data.Events.RemoveAll(e => e.Id == id) == 0)
        {
            return;
        }

        EventCalendar.Update(_data, Today, Now);
        await PersistAsync();
    }
}
