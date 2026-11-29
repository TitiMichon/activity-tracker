using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>How far a task split into subtasks is.</summary>
public static class SubtaskProgress
{
    /// <summary>"2/5" for a task with subtasks; null for a simple task.</summary>
    public static string? Text(TaskItem task) =>
        task.Subtasks.Count == 0 ? null : $"{task.Subtasks.Count(s => s.Done)}/{task.Subtasks.Count}";

    /// <summary>The task has subtasks and every one is ticked.</summary>
    public static bool AllDone(TaskItem task) => task.Subtasks.Count > 0 && task.Subtasks.All(s => s.Done);

    /// <summary>Ticking every subtask ticks the task (unless turned off for it).</summary>
    public static bool CompletesTask(TaskItem task) => !task.KeepOpenWhenSubtasksDone && AllDone(task);

    /// <summary>Moves <paramref name="subtask"/> by <paramref name="offset"/> places, within the list. False when it cannot move.</summary>
    public static bool Move(TaskItem task, Subtask subtask, int offset)
    {
        var from = task.Subtasks.IndexOf(subtask);
        var to = Math.Clamp(from + offset, 0, task.Subtasks.Count - 1);
        if (from < 0 || to == from)
        {
            return false;
        }

        task.Subtasks.RemoveAt(from);
        task.Subtasks.Insert(to, subtask);
        return true;
    }
}
