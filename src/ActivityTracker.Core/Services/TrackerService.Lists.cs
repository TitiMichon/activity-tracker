using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>The to-do lists of the Todo tab (#129).</summary>
public sealed partial class TrackerService
{
    /// <summary>Today, Backlog, then the lists the user made (see <see cref="Services.TodoLists.All"/>).</summary>
    public IReadOnlyList<TodoList> TodoLists => Services.TodoLists.All(_data.Lists);

    public TodoList? GetList(Guid id) => TodoLists.FirstOrDefault(l => l.Id == id);

    /// <summary>The items a list shows (see <see cref="Services.TodoLists.Items"/>), after the change of day.</summary>
    public IReadOnlyList<TaskItem> TodoItems(Guid listId)
    {
        RollTodoDay();
        return Services.TodoLists.Items(_data.Tasks, listId, Today);
    }

    /// <summary>The list an item belongs to.</summary>
    public TodoList ListOf(TaskItem task) => GetList(task.ListId) ?? GetList(TodoList.BacklogId)!;

    public TodoSettings TodoSettings => _data.Settings.Todo;

    public async Task SetTodayAtMidnightAsync(TodayAtMidnight choice)
    {
        _data.Settings.Todo.AtMidnight = choice;
        await PersistAsync();
    }

    /// <summary>Adds a list at the end.</summary>
    /// <exception cref="ArgumentException">The name is empty or too long.</exception>
    /// <param name="icon">Its icon (#294); null for none.</param>
    /// <param name="color">Its background (#294); null for the theme's or the preset's.</param>
    public async Task<TodoList> CreateListAsync(string name, string? icon = null, string? color = null)
    {
        var list = new TodoList { Name = CleanListName(name), Icon = CleanIcon(icon) };
        PaintNewList(list, color);
        _data.Lists.Add(list);
        await PersistAsync();
        return list;
    }

    /// <exception cref="ArgumentException">The name is empty or too long.</exception>
    /// <exception cref="InvalidOperationException">Today, Backlog or a locked list.</exception>
    public async Task RenameListAsync(Guid id, string name)
    {
        var list = RequireOwnList(id);
        RequireUnlocked(list);
        list.Name = CleanListName(name);
        await PersistAsync();
    }

    /// <summary>Background and text colors of a list (null for the theme's); Today and Backlog can have them too.</summary>
    /// <exception cref="InvalidOperationException">The list is locked.</exception>
    public async Task SetListColorsAsync(Guid id, string? color, string? textColor)
    {
        var list = SavedList(id);
        RequireUnlocked(list);
        if (color != list.Color)
        {
            // Picked by hand: the list keeps it under every preset (#148).
            list.ColorSlot = null;
            list.OwnColor = null;
        }

        list.Color = color;
        list.TextColor = textColor;
        await PersistAsync();
    }

    public async Task SetListLockedAsync(Guid id, bool locked)
    {
        SavedList(id).Locked = locked;
        await PersistAsync();
    }

    /// <summary>Shows the list on Today as a card (#143); Today's own list is always there.</summary>
    /// <exception cref="InvalidOperationException">Today's own list.</exception>
    public async Task SetListPinnedAsync(Guid id, bool pinned)
    {
        if (id == TodoList.TodayId)
        {
            throw new InvalidOperationException("Today is always on Today.");
        }

        SavedList(id).PinnedOnToday = pinned;
        await PersistAsync();
    }

    /// <summary>The lists pinned on Today, in their order (#143).</summary>
    public IReadOnlyList<TodoList> PinnedLists => TodoLists.Where(l => l.PinnedOnToday && l.Id != TodoList.TodayId).ToList();

    /// <summary>A copy of the list after it, named "… (copy)", with copies of its items (without their views).</summary>
    public async Task<TodoList> DuplicateListAsync(Guid id)
    {
        var source = GetList(id) ?? throw new KeyNotFoundException($"List {id} not found.");
        var name = source.Name.Length + " (copy)".Length > TodoList.MaxNameLength
            ? source.Name[..(TodoList.MaxNameLength - " (copy)".Length)] + " (copy)"
            : source.Name + " (copy)";
        var copy = new TodoList
        {
            Name = name, Color = source.Color, TextColor = source.TextColor, ColorSlot = source.ColorSlot, OwnColor = source.OwnColor,
            Icon = source.Icon, Routine = source.Routine?.Select(i => CopyOf(i, Today)).ToList(), // a routine: its elements and cares (#291)
        };
        var index = _data.Lists.FindIndex(l => l.Id == id);
        _data.Lists.Insert(TodoList.IsBuiltIn(id) || index < 0 ? _data.Lists.Count : index + 1, copy);
        foreach (var item in Services.TodoLists.Items(_data.Tasks, id, Today).Where(t => t is { CareId: null, RoutineItemId: null }).ToList())
        {
            _data.Tasks.Add(new TaskItem
            {
                Title = item.Title,
                Notes = item.Notes,
                ListId = copy.Id,
                DueDate = item.DueDate,
                ActivityId = item.ActivityId,
                KeepOpenWhenSubtasksDone = item.KeepOpenWhenSubtasksDone,
                Subtasks = item.Subtasks.Select(s => new Subtask { Title = s.Title, Done = s.Done }).ToList(),
                CreatedAt = Now,
                DoneAt = item.DoneAt is null ? null : Now,
            });
        }

        await PersistAsync();
        return copy;
    }

    /// <summary>Deletes a list the user made, with its items.</summary>
    /// <returns>What <see cref="RestoreListAsync"/> needs to undo it.</returns>
    /// <exception cref="InvalidOperationException">Today, Backlog or a locked list.</exception>
    public async Task<DeletedList> DeleteListAsync(Guid id)
    {
        var list = RequireOwnList(id);
        RequireUnlocked(list);
        var deleted = new DeletedList(list, _data.Lists.IndexOf(list),
            _data.Tasks.Select((t, i) => (Task: t, Index: i)).Where(p => p.Task.ListId == id).ToList());
        _data.Lists.Remove(list);
        _data.Tasks.RemoveAll(t => t.ListId == id);
        await PersistAsync();
        return deleted;
    }

    /// <summary>Puts a deleted list back with its items at their places (undo).</summary>
    public async Task RestoreListAsync(DeletedList deleted)
    {
        if (GetList(deleted.List.Id) is not null)
        {
            return;
        }

        _data.Lists.Insert(Math.Clamp(deleted.Index, 0, _data.Lists.Count), deleted.List);
        foreach (var (task, index) in deleted.Items.OrderBy(p => p.Index))
        {
            if (task.ActivityId is { } activityId && GetActivity(activityId) is null)
            {
                task.ActivityId = null;
            }

            _data.Tasks.Insert(Math.Clamp(index, 0, _data.Tasks.Count), task);
        }

        await PersistAsync();
    }

    /// <summary>Checks or unchecks items (check / uncheck all); allowed in a locked list.</summary>
    /// <returns>The items whose state changed, to undo.</returns>
    public async Task<IReadOnlyList<Guid>> SetTasksDoneAsync(IEnumerable<Guid> ids, bool done)
    {
        var changed = new List<Guid>();
        foreach (var task in ids.Select(GetTask).OfType<TaskItem>().Where(t => t.IsDone != done))
        {
            task.DoneAt = done ? Now : null;
            if (!done && !task.KeepOpenWhenSubtasksDone && SubtaskProgress.AllDone(task))
            {
                foreach (var subtask in task.Subtasks)
                {
                    subtask.Done = false;
                }
            }

            changed.Add(task.Id);
        }

        if (changed.Count > 0)
        {
            await PersistAsync();
        }

        return changed;
    }

    /// <summary>
    /// Shows items of a list the user made in Today or Backlog too (<see cref="TodoList.TodayId"/>,
    /// <see cref="TodoList.BacklogId"/>), or only in their list (null). Items of Today and Backlog are left as they are.
    /// </summary>
    /// <exception cref="InvalidOperationException">An item is in a locked list.</exception>
    public async Task SetTasksViewAsync(IEnumerable<Guid> ids, Guid? viewIn)
    {
        if (viewIn is { } v && !TodoList.IsBuiltIn(v))
        {
            throw new ArgumentException("Items can only be shown in Today or Backlog.", nameof(viewIn));
        }

        foreach (var task in ids.Select(RequireTask).Where(t => !TodoList.IsBuiltIn(t.ListId)))
        {
            RequireUnlocked(task);
            task.ViewIn = viewIn;
        }

        await PersistAsync();
    }

    /// <summary>Links items to an activity, or unlinks them with null (see <see cref="LinkTaskAsync"/>).</summary>
    public async Task LinkTasksAsync(IEnumerable<Guid> ids, Guid? activityId)
    {
        foreach (var id in ids.ToList())
        {
            await LinkTaskAsync(id, activityId);
        }
    }

    /// <summary>Sets or clears the date of items (see <see cref="SetTaskDueDateAsync"/>).</summary>
    public async Task SetTasksDueDateAsync(IEnumerable<Guid> ids, DateOnly? date)
    {
        foreach (var task in ids.Select(RequireTask).ToList())
        {
            RequireUnlocked(task);
            task.DueDate = date;
        }

        await PersistAsync();
    }

    /// <summary>
    /// Swipe in Today: the item goes to Backlog (an item of another list keeps its place there and gets a view in Backlog).
    /// A date that brought it into Today is cleared.
    /// </summary>
    public async Task SendToBacklogAsync(Guid id)
    {
        var task = RequireTask(id);
        if (task.DueDate <= Today)
        {
            task.DueDate = null;
        }

        if (task.ListId == TodoList.TodayId)
        {
            task.ListId = TodoList.BacklogId;
        }
        else if (!TodoList.IsBuiltIn(task.ListId))
        {
            task.ViewIn = TodoList.BacklogId;
        }

        await PersistAsync();
    }

    /// <summary>Swipe in Backlog: the item goes to Today (an item of another list gets a view in Today).</summary>
    public async Task SendToTodayAsync(Guid id)
    {
        var task = RequireTask(id);
        if (task.ListId == TodoList.BacklogId)
        {
            task.ListId = TodoList.TodayId;
        }
        else if (!TodoList.IsBuiltIn(task.ListId))
        {
            task.ViewIn = TodoList.TodayId;
        }

        await PersistAsync();
    }

    /// <summary>Puts an item back where it was before a swipe (undo).</summary>
    public async Task RestorePlaceAsync(Guid id, Guid listId, Guid? viewIn, DateOnly? dueDate)
    {
        if (GetTask(id) is not { } task)
        {
            return;
        }

        task.ListId = GetList(listId) is null ? TodoList.BacklogId : listId;
        task.ViewIn = viewIn;
        task.DueDate = dueDate;
        await PersistAsync();
    }

    /// <summary>The midnight change of the to-do lists and the events' to-dos, in memory (saved with the next change).</summary>
    private void RollTodoDay()
    {
        if (_loaded)
        {
            Services.TodoLists.Rollover(_data, Today);
            EventCalendar.Update(_data, Today, Now); // the events' to-dos whose day has come (#248)
            Routines.Update(_data, Today, Now); // and the routines' cares that are due (#291)
        }
    }

    private static string CleanListName(string name)
    {
        var clean = name?.Trim() ?? "";
        if (clean.Length == 0)
        {
            throw new ArgumentException("A list needs a name.", nameof(name));
        }

        if (clean.Length > TodoList.MaxNameLength)
        {
            throw new ArgumentException($"A list name has at most {TodoList.MaxNameLength} characters.", nameof(name));
        }

        return clean;
    }

    /// <summary>The saved list, Today and Backlog included (saved the first time they change).</summary>
    private TodoList SavedList(Guid id)
    {
        if (_data.Lists.FirstOrDefault(l => l.Id == id) is { } saved)
        {
            return saved;
        }

        if (!TodoList.IsBuiltIn(id))
        {
            throw new KeyNotFoundException($"List {id} not found.");
        }

        var list = new TodoList { Id = id, Name = id == TodoList.TodayId ? Services.TodoLists.TodayName : Services.TodoLists.BacklogName };
        _data.Lists.Insert(id == TodoList.TodayId ? 0 : Math.Min(1, _data.Lists.Count), list);
        return list;
    }

    private TodoList RequireOwnList(Guid id) =>
        TodoList.IsBuiltIn(id) ? throw new InvalidOperationException("Today and Backlog cannot be renamed or deleted.")
        : _data.Lists.FirstOrDefault(l => l.Id == id) ?? throw new KeyNotFoundException($"List {id} not found.");

    private static void RequireUnlocked(TodoList list)
    {
        if (list.Locked)
        {
            throw new InvalidOperationException($"“{list.Name}” is locked.");
        }
    }

    /// <summary>Items of a locked list can only be checked and unchecked.</summary>
    private void RequireUnlocked(TaskItem task)
    {
        if (_data.Lists.FirstOrDefault(l => l.Id == task.ListId) is { Locked: true } list)
        {
            RequireUnlocked(list);
        }
    }
}

/// <summary>A deleted list with its items and their places, to undo the deletion.</summary>
public sealed record DeletedList(TodoList List, int Index, IReadOnlyList<(TaskItem Task, int Index)> Items);
