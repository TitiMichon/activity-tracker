using System.Text.Json.Serialization;

namespace ActivityTracker.Core.Models;

/// <summary>
/// Something to do once (repair the car, buy a present...): an item of a to-do list (#129), Today, Backlog or a list
/// the user made.
/// Named TaskItem so it never clashes with <see cref="System.Threading.Tasks.Task"/>.
/// </summary>
public sealed class TaskItem
{
    public const int MaxTitleLength = 200;
    public const int MaxNotesLength = 4000;
    public const int MaxSubtasks = 100;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = "";

    public string? Notes { get; set; }

    /// <summary>The list the item belongs to: <see cref="TodoList.TodayId"/>, <see cref="TodoList.BacklogId"/> (the default,
    /// also for tasks saved before the lists) or a list the user made.</summary>
    public Guid ListId { get; set; } = TodoList.BacklogId;

    /// <summary>
    /// For an item of a list the user made: also shown in Today or Backlog (<see cref="TodoList.TodayId"/> or
    /// <see cref="TodoList.BacklogId"/>), the same item, so checking it there checks it in its list. Null: only in its list.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ViewIn { get; set; }

    /// <summary>Before the lists (#129): the day planned for the task. Cleared when the lists came; no longer used.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? PlannedDay { get; set; }

    /// <summary>The item's date: it shows in Today from that day until it is checked, and is overdue after it.</summary>
    public DateOnly? DueDate { get; set; }

    /// <summary>Steps of the task (one level), in display order.</summary>
    public List<Subtask> Subtasks { get; set; } = [];

    /// <summary>
    /// False (the default): ticking every subtask ticks the task and unticking one reopens it.
    /// True: the task is only ticked by hand.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool KeepOpenWhenSubtasksDone { get; set; }

    /// <summary>Optional activity the task belongs to (e.g. "Learn a partition" for Music).</summary>
    public Guid? ActivityId { get; set; }

    /// <summary>
    /// For a to-do of an event (#248): the event, and the day of the event it is for. Its <see cref="ListId"/> is the
    /// event's id: it belongs to no list, and shows in Today from its <see cref="DueDate"/> until the event is over.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? EventId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? EventDate { get; set; }

    /// <summary>For the to-do of a routine's care (#291): the care. Its <see cref="ListId"/> is the routine.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CareId { get; set; }

    /// <summary>For a plain to-do of a routine's element (#296), e.g. "Insecticide" for the Monstera.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? RoutineItemId { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>When the task was ticked; null while it is still to do.</summary>
    public DateTime? DoneAt { get; set; }

    [JsonIgnore]
    public bool IsDone => DoneAt is not null;
}

/// <summary>One step of a <see cref="TaskItem"/> (e.g. "Clean the windows" in "Cleanup").</summary>
public sealed class Subtask
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = "";

    public bool Done { get; set; }
}
