using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Things to do some day (#129): open items of Backlog and items of other lists with a view in Backlog, except the ones
/// whose date has come (they are in Today, see <see cref="TodayTasks"/>).
/// </summary>
public static class Backlog
{
    /// <summary>A task due within this many days gets the "soon" badge.</summary>
    public const int SoonDays = 3;

    /// <summary>Open items of Backlog not in Today, the newest on top (#327).</summary>
    public static IReadOnlyList<TaskItem> For(IEnumerable<TaskItem> tasks, DateOnly today) =>
        TodoLists.Ordered(tasks.Where(t => !t.IsDone && IsIn(t) && TodayTasks.TimingOf(t, today) is not (TaskTiming.Overdue or TaskTiming.DueToday)));

    /// <summary>An item of Backlog, or with a view in it.</summary>
    public static bool IsIn(TaskItem task) => task.ListId == TodoList.BacklogId || task.ViewIn == TodoList.BacklogId;

    /// <summary>"due tomorrow", "due in 3 days", "due Fri 4 Dec"; null without a later date.</summary>
    public static string? DueTag(TaskItem task, DateOnly today) => task.DueDate is not { } due || due <= today ? null
        : due == today.AddDays(1) ? "due tomorrow"
        : IsDueSoon(task, today) ? $"due in {due.DayNumber - today.DayNumber} days"
        : $"due {TodayTasks.Day(due, today)}";

    /// <summary>Due in the next <see cref="SoonDays"/> days.</summary>
    public static bool IsDueSoon(TaskItem task, DateOnly today) =>
        task.DueDate is { } due && due > today && due.DayNumber - today.DayNumber <= SoonDays;
}
