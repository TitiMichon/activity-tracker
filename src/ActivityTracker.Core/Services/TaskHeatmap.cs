using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Heatmaps of the tasks done, for all tasks or for an activity's roadmap (<see cref="TaskItem.ActivityId"/>):
/// each ticked task counts once, on the day and at the time it was ticked (<see cref="TaskItem.DoneAt"/>).
/// Open tasks are left out, and a task unticked then ticked again counts on its last tick.
/// The maps are the ones of the activities (<see cref="HeatmapBuilder"/>, <see cref="WeekHourBuilder"/>), with
/// a task done in place of an entry, so they look and read the same.
/// </summary>
public static class TaskHeatmap
{
    /// <summary>The tasks ticked, all of them (null) or those of one activity's roadmap.</summary>
    public static IEnumerable<TaskItem> Done(IEnumerable<TaskItem> tasks, Guid? activityId = null) =>
        tasks.Where(t => t.DoneAt is not null && (activityId is null || t.ActivityId == activityId));

    /// <summary>Tasks done per day (GitHub-style). The cells have no color of their own.</summary>
    /// <param name="activityId">Null for every task, else the roadmap of that activity.</param>
    public static Heatmap Build(IEnumerable<TaskItem> tasks, Guid? activityId, DateOnly from, DateOnly to, DayOfWeek firstDay) =>
        HeatmapBuilder.Build(null, AsEntries(tasks, activityId), from, to, firstDay);

    /// <summary>
    /// Tasks done per weekday × hour. A task ticked at exactly 00:00:00 is left out and counted in
    /// <see cref="WeekHourMap.Untimed"/>, like entries (see <see cref="WeekHourBuilder.HasTime"/>).
    /// </summary>
    public static WeekHourMap ByHour(IEnumerable<TaskItem> tasks, Guid? activityId, DateOnly from, DateOnly to, DayOfWeek firstDay) =>
        WeekHourBuilder.Build(null, AsEntries(tasks, activityId), from, to, firstDay);

    /// <summary>"1 task done", "3 tasks done".</summary>
    public static string CountText(int count) => count == 1 ? "1 task done" : $"{count} tasks done";

    private static List<Entry> AsEntries(IEnumerable<TaskItem> tasks, Guid? activityId) =>
        Done(tasks, activityId).Select(t => new Entry { ActivityId = t.ActivityId ?? Guid.Empty, Timestamp = t.DoneAt!.Value }).ToList();
}
