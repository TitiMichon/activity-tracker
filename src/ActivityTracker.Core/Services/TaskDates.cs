using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>Quick choices of the task editor's date pickers.</summary>
public enum QuickDay
{
    Today,
    Tomorrow,

    /// <summary>The first day of next week (see the first day of the week in Settings).</summary>
    NextWeek,
}

/// <summary>How pressing a task is, for its styling.</summary>
public enum TaskUrgency
{
    None,

    /// <summary>Due in the next <see cref="Backlog.SoonDays"/> days.</summary>
    Soon,

    DueToday,

    /// <summary>Open and past its due date.</summary>
    Overdue,
}

/// <summary>Planned day and due date of tasks: quick choices, labels, urgency.</summary>
public static class TaskDates
{
    public static DateOnly Quick(QuickDay choice, DateOnly today, DayOfWeek firstDayOfWeek) => choice switch
    {
        QuickDay.Today => today,
        QuickDay.Tomorrow => today.AddDays(1),
        QuickDay.NextWeek => CalendarMath.StartOfWeek(today, firstDayOfWeek).AddDays(7),
        _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, null),
    };

    /// <summary>"today", "tomorrow", "yesterday", "Mon 23 Nov" (with the year when it is not this year's).</summary>
    public static string Label(DateOnly day, DateOnly today) => day == today ? "today" : TodayTasks.Day(day, today);

    /// <summary>Done tasks are never urgent.</summary>
    public static TaskUrgency Urgency(TaskItem task, DateOnly today) =>
        task.IsDone || task.DueDate is not { } due ? TaskUrgency.None
        : due < today ? TaskUrgency.Overdue
        : due == today ? TaskUrgency.DueToday
        : Backlog.IsDueSoon(task, today) ? TaskUrgency.Soon
        : TaskUrgency.None;
}
