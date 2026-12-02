using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    public IReadOnlyList<TaskItem> Tasks => _data.Tasks;

    public TaskItem? GetTask(Guid id) => _data.Tasks.FirstOrDefault(t => t.Id == id);

    /// <summary>Tasks on today's list (see <see cref="TodayTasks.For"/>).</summary>
    public IReadOnlyList<TaskItem> TasksToday() => TodoItems(TodoList.TodayId);

    /// <summary>Open tasks not on today's list (see <see cref="Backlog.For"/>).</summary>
    public IReadOnlyList<TaskItem> Backlog() => TodoItems(TodoList.BacklogId);

    /// <summary>Adds an item at the end of a list (Backlog by default).</summary>
    /// <exception cref="ArgumentException">The title is empty or too long.</exception>
    /// <exception cref="KeyNotFoundException">The activity or the list does not exist.</exception>
    /// <exception cref="InvalidOperationException">The list is locked.</exception>
    public async Task<TaskItem> AddTaskAsync(string title, Guid? listId = null, DateOnly? dueDate = null, Guid? activityId = null)
    {
        var list = GetList(listId ?? TodoList.BacklogId) ?? throw new KeyNotFoundException($"List {listId} not found.");
        RequireUnlocked(list);
        var task = new TaskItem
        {
            Title = TaskValidator.CleanTitle(title),
            ListId = list.Id,
            DueDate = dueDate,
            ActivityId = activityId,
            CreatedAt = Now,
        };
        RequireActivityOrNone(task.ActivityId);
        _data.Tasks.Add(task);
        await PersistAsync();
        return task;
    }

    /// <summary>Adds or replaces a task (an undone deletion goes back to its place with <see cref="RestoreTaskAsync"/>).</summary>
    /// <exception cref="ArgumentException">A title is empty or too long, or there are too many subtasks.</exception>
    /// <exception cref="KeyNotFoundException">The activity does not exist.</exception>
    public async Task SaveTaskAsync(TaskItem task)
    {
        TaskValidator.Clean(task);
        RequireActivityOrNone(task.ActivityId);
        if (task.CreatedAt == default)
        {
            task.CreatedAt = Now;
        }

        var index = _data.Tasks.FindIndex(t => t.Id == task.Id);
        if (index >= 0)
        {
            _data.Tasks[index] = task;
        }
        else
        {
            _data.Tasks.Add(task);
        }

        await PersistAsync();
    }

    public async Task SetTaskDoneAsync(Guid id, bool done)
    {
        var task = RequireTask(id);
        if (task.IsDone == done)
        {
            return;
        }

        task.DoneAt = done ? Now : null;
        await PersistAsync();
    }

    /// <exception cref="ArgumentException">The title is empty or too long.</exception>
    public async Task RenameTaskAsync(Guid id, string title)
    {
        RequireUnlocked(RequireTask(id));
        RequireTask(id).Title = TaskValidator.CleanTitle(title);
        await PersistAsync();
    }

    /// <summary>Sets or clears (null) the date: the item shows in Today from that day until it is checked.</summary>
    public async Task SetTaskDueDateAsync(Guid id, DateOnly? dueDate)
    {
        RequireUnlocked(RequireTask(id));
        RequireTask(id).DueDate = dueDate;
        await PersistAsync();
    }

    /// <summary>Deletes a task.</summary>
    /// <returns>Its place in the list, to put it back with <see cref="RestoreTaskAsync"/>; -1 if it did not exist.</returns>
    public async Task<int> DeleteTaskAsync(Guid id)
    {
        var index = _data.Tasks.FindIndex(t => t.Id == id);
        if (index >= 0)
        {
            RequireUnlocked(_data.Tasks[index]);
            _data.Tasks.RemoveAt(index);
            await PersistAsync();
        }

        return index;
    }

    /// <summary>Puts a deleted task back at its place (undo), so it keeps its place in its activity's roadmap.</summary>
    public async Task RestoreTaskAsync(TaskItem task, int index)
    {
        if (GetTask(task.Id) is not null)
        {
            return;
        }

        if (task.ActivityId is { } activityId && GetActivity(activityId) is null)
        {
            task.ActivityId = null; // the activity was deleted meanwhile
        }

        if (GetList(task.ListId) is null)
        {
            task.ListId = TodoList.BacklogId; // its list was deleted meanwhile
        }

        _data.Tasks.Insert(Math.Clamp(index, 0, _data.Tasks.Count), task);
        await PersistAsync();
    }

    // ---------- Roadmaps ----------

    /// <summary>The tasks linked to an activity, in roadmap order (see <see cref="Services.Roadmap"/>).</summary>
    public IReadOnlyList<TaskItem> Roadmap(Guid activityId) => Services.Roadmap.For(_data.Tasks, activityId);

    /// <summary>
    /// Links a task to an activity (it goes at the end of that activity's roadmap), or unlinks it with null.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The task or the activity does not exist.</exception>
    public async Task LinkTaskAsync(Guid taskId, Guid? activityId)
    {
        var task = RequireTask(taskId);
        RequireActivityOrNone(activityId);
        RequireUnlocked(task);
        if (task.ActivityId == activityId)
        {
            return;
        }

        task.ActivityId = activityId;
        if (activityId is not null)
        {
            _data.Tasks.Remove(task);
            _data.Tasks.Add(task);
        }

        await PersistAsync();
    }

    /// <summary>Moves a task up (negative <paramref name="offset"/>) or down its activity's roadmap.</summary>
    public async Task MoveRoadmapTaskAsync(Guid taskId, int offset)
    {
        if (Services.Roadmap.Move(_data.Tasks, RequireTask(taskId), offset))
        {
            await PersistAsync();
        }
    }

    /// <summary>Adds a subtask at the end of the list.</summary>
    /// <exception cref="ArgumentException">The title is empty or too long, or the task has the maximum number of subtasks.</exception>
    public async Task<Subtask> AddSubtaskAsync(Guid taskId, string title)
    {
        var task = RequireTask(taskId);
        RequireUnlocked(task);
        var subtask = new Subtask { Title = TaskValidator.CleanTitle(title, "A subtask") };
        if (task.Subtasks.Count >= TaskItem.MaxSubtasks)
        {
            throw new ArgumentException($"A task has at most {TaskItem.MaxSubtasks} subtasks.", nameof(title));
        }

        task.Subtasks.Add(subtask);
        await PersistAsync();
        return subtask;
    }

    /// <summary>
    /// Ticks or unticks a subtask. Ticking the last open one ticks the task, unticking one reopens it,
    /// unless <see cref="TaskItem.KeepOpenWhenSubtasksDone"/> is set.
    /// </summary>
    public async Task SetSubtaskDoneAsync(Guid taskId, Guid subtaskId, bool done)
    {
        var (task, subtask) = RequireSubtask(taskId, subtaskId);
        if (subtask.Done == done)
        {
            return;
        }

        subtask.Done = done;
        if (!task.KeepOpenWhenSubtasksDone)
        {
            if (done && SubtaskProgress.AllDone(task))
            {
                task.DoneAt ??= Now;
            }
            else if (!done)
            {
                task.DoneAt = null;
            }
        }

        await PersistAsync();
    }

    /// <exception cref="ArgumentException">The title is empty or too long.</exception>
    public async Task RenameSubtaskAsync(Guid taskId, Guid subtaskId, string title)
    {
        RequireUnlocked(RequireTask(taskId));
        RequireSubtask(taskId, subtaskId).Subtask.Title = TaskValidator.CleanTitle(title, "A subtask");
        await PersistAsync();
    }

    /// <summary>Removes a subtask; when the ones left are all ticked, the task is ticked (unless turned off).</summary>
    public async Task DeleteSubtaskAsync(Guid taskId, Guid subtaskId)
    {
        var (task, subtask) = RequireSubtask(taskId, subtaskId);
        RequireUnlocked(task);
        task.Subtasks.Remove(subtask);
        if (SubtaskProgress.CompletesTask(task))
        {
            task.DoneAt ??= Now;
        }

        await PersistAsync();
    }

    /// <summary>Puts a deleted subtask back at its place (undo).</summary>
    public async Task RestoreSubtaskAsync(Guid taskId, Subtask subtask, int index)
    {
        var task = RequireTask(taskId);
        if (task.Subtasks.Any(s => s.Id == subtask.Id))
        {
            return;
        }

        task.Subtasks.Insert(Math.Clamp(index, 0, task.Subtasks.Count), subtask);
        if (!subtask.Done && !task.KeepOpenWhenSubtasksDone)
        {
            task.DoneAt = null;
        }

        await PersistAsync();
    }

    /// <summary>Moves a subtask up (negative <paramref name="offset"/>) or down the list.</summary>
    public async Task MoveSubtaskAsync(Guid taskId, Guid subtaskId, int offset)
    {
        var (task, subtask) = RequireSubtask(taskId, subtaskId);
        if (SubtaskProgress.Move(task, subtask, offset))
        {
            await PersistAsync();
        }
    }

    /// <summary>Unticks every subtask and reopens the task, to use the list again (e.g. groceries).</summary>
    public async Task UntickAllSubtasksAsync(Guid taskId)
    {
        var task = RequireTask(taskId);
        foreach (var subtask in task.Subtasks)
        {
            subtask.Done = false;
        }

        task.DoneAt = null;
        await PersistAsync();
    }

    /// <summary>
    /// Whether ticking every subtask ticks the task. Turning it back on ticks a task whose subtasks are all done.
    /// </summary>
    public async Task SetKeepOpenWhenSubtasksDoneAsync(Guid taskId, bool keepOpen)
    {
        var task = RequireTask(taskId);
        task.KeepOpenWhenSubtasksDone = keepOpen;
        if (SubtaskProgress.CompletesTask(task))
        {
            task.DoneAt ??= Now;
        }

        await PersistAsync();
    }

    /// <summary>Tasks of a deleted activity are kept, without the link (an archived activity keeps its tasks linked).</summary>
    private void UnlinkTasks(Guid activityId)
    {
        foreach (var task in _data.Tasks.Where(t => t.ActivityId == activityId))
        {
            task.ActivityId = null;
        }
    }

    private void RequireActivityOrNone(Guid? activityId)
    {
        if (activityId is { } id && GetActivity(id) is null)
        {
            throw new KeyNotFoundException($"Activity {id} not found.");
        }
    }

    private TaskItem RequireTask(Guid id) => GetTask(id) ?? throw new KeyNotFoundException($"Task {id} not found.");

    private (TaskItem Task, Subtask Subtask) RequireSubtask(Guid taskId, Guid subtaskId)
    {
        var task = RequireTask(taskId);
        var subtask = task.Subtasks.FirstOrDefault(s => s.Id == subtaskId)
            ?? throw new KeyNotFoundException($"Subtask {subtaskId} not found.");
        return (task, subtask);
    }
}
