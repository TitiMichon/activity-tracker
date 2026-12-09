using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>Why a task is on Today's list.</summary>
public enum TaskTiming
{
    /// <summary>Its date has passed.</summary>
    Overdue,

    /// <summary>Its date is that day.</summary>
    DueToday,

    /// <summary>Put in Today (an item of Today, or of another list with a view in Today).</summary>
    InToday,

    /// <summary>Not on Today's list.</summary>
    NotScheduled,
}

/// <summary>Which tasks Today's list shows (#129): Today is "things to do now", not a date.</summary>
public static class TodayTasks
{
    /// <summary>
    /// Items of Today, items of other lists with a view in Today, and items whose date has come, while unchecked;
    /// checked ones stay until the end of the day they were checked. An event's to-do (#248) goes once the event is over. Unchecked first, in list order; checked ones last,
    /// in the order they were checked.
    /// </summary>
    public static IReadOnlyList<TaskItem> For(IEnumerable<TaskItem> tasks, DateOnly today) =>
        tasks.Where(t => TimingOf(t, today) != TaskTiming.NotScheduled && (!t.IsDone || DoneOn(t, today))
                && !(t.EventDate < today && !t.IsDone)) // an event's to-do goes once the event is over (#248)
            .OrderBy(t => t.IsDone)
            .ThenBy(t => t.DoneAt)
            .ToList();

    /// <summary>The most urgent reason for the task to be on Today's list (whether checked or not).</summary>
    public static TaskTiming TimingOf(TaskItem task, DateOnly today) =>
        task.DueDate < today ? TaskTiming.Overdue
        : task.DueDate == today ? TaskTiming.DueToday
        : task.ListId == TodoList.TodayId || task.ViewIn == TodoList.TodayId ? TaskTiming.InToday
        : TaskTiming.NotScheduled;

    /// <summary>
    /// Short label shown next to an open task's title: "overdue, was due Fri 13", "due today", "due tomorrow";
    /// null without a date, and for done tasks.
    /// </summary>
    public static string? Tag(TaskItem task, DateOnly today) => task.IsDone ? null : TimingOf(task, today) switch
    {
        TaskTiming.Overdue => $"overdue, was due {Day(task.DueDate!.Value, today)}",
        TaskTiming.DueToday => "due today",
        _ => Backlog.DueTag(task, today),
    };

    internal static string Day(DateOnly day, DateOnly today) =>
        day == today.AddDays(-1) ? "yesterday"
        : day == today.AddDays(1) ? "tomorrow"
        : day.ToString(day.Year == today.Year ? "ddd d MMM" : "ddd d MMM yyyy");

    private static bool DoneOn(TaskItem task, DateOnly day) => DateOnly.FromDateTime(task.DoneAt!.Value) == day;
}
