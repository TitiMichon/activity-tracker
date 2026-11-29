using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The tasks linked to an activity (<see cref="TaskItem.ActivityId"/>), toward its long-term goal: Music → read notes,
/// learn a partition... Their order is the order of the saved task list, so it needs no field of its own.
/// Ticking one never logs an entry of the activity: practice and milestones are measured separately.
/// </summary>
public static class Roadmap
{
    /// <summary>The tasks of <paramref name="activityId"/>'s roadmap, done ones included, in roadmap order.</summary>
    public static IReadOnlyList<TaskItem> For(IEnumerable<TaskItem> tasks, Guid activityId) =>
        tasks.Where(t => t.ActivityId == activityId).ToList();

    /// <summary>"2 / 5" (tasks done / tasks); null for an activity without roadmap.</summary>
    public static string? Text(IEnumerable<TaskItem> tasks, Guid activityId)
    {
        var roadmap = For(tasks, activityId);
        return roadmap.Count == 0 ? null : $"{roadmap.Count(t => t.IsDone)} / {roadmap.Count}";
    }

    /// <summary>
    /// When an open roadmap task is to be done: "today", "since Tue 10", "overdue, was due Fri 13", "due Fri 4 Dec",
    /// "planned Mon 23 Nov"; null when done or not planned at all.
    /// </summary>
    public static string? Tag(TaskItem task, DateOnly today) =>
        task.IsDone ? null
        : TodayTasks.TimingOf(task, today) == TaskTiming.Planned ? "today"
        : TodayTasks.Tag(task, today) ?? Backlog.PlannedTag(task, today);

    /// <summary>
    /// Moves <paramref name="task"/> by <paramref name="offset"/> places among the tasks of its roadmap, in
    /// <paramref name="all"/>: the other tasks keep their places. False when it cannot move.
    /// </summary>
    public static bool Move(List<TaskItem> all, TaskItem task, int offset)
    {
        if (task.ActivityId is not { } activityId)
        {
            return false;
        }

        var slots = Enumerable.Range(0, all.Count).Where(i => all[i].ActivityId == activityId).ToList();
        var items = slots.Select(i => all[i]).ToList();
        var from = items.IndexOf(task);
        var to = Math.Clamp(from + offset, 0, items.Count - 1);
        if (from < 0 || to == from)
        {
            return false;
        }

        items.RemoveAt(from);
        items.Insert(to, task);
        for (var i = 0; i < slots.Count; i++)
        {
            all[slots[i]] = items[i];
        }

        return true;
    }
}
