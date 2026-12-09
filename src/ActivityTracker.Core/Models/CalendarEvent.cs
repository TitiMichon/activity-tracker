namespace ActivityTracker.Core.Models;

/// <summary>How often an event comes back (#248).</summary>
public enum EventRepeat
{
    Never,
    EveryWeek,
    EveryMonth,
    EveryYear,
}

/// <summary>
/// An event of the calendar (#248): a drawing evening, an appointment, a birthday. Its to-dos come in Today on their
/// day, each time the event comes.
/// </summary>
public sealed class CalendarEvent
{
    public const int MaxTitleLength = 100;
    public const int MaxNoteLength = 2000;
    public const int MaxTodos = 30;
    public const int MaxDaysBefore = 60;
    public const string DefaultColor = "#ec4899";

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = "";

    /// <summary>The day it is, the first one for a repeating event.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Its time; null for the whole day.</summary>
    public TimeOnly? Time { get; set; }

    public string Color { get; set; } = DefaultColor;

    public string? Note { get; set; }

    public EventRepeat Repeat { get; set; }

    /// <summary>What to do for it, each with its day.</summary>
    public List<EventTodo> Todos { get; set; } = [];
}

/// <summary>A to-do of an event: it comes in Today <see cref="DaysBefore"/> days before the event (0: on the day).</summary>
public sealed class EventTodo
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = "";

    public int DaysBefore { get; set; }
}
