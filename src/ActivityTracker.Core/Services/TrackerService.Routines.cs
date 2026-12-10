using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>The routines (#291): lists of elements with cares that come back by themselves.</summary>
public sealed partial class TrackerService
{
    /// <summary>Adds a routine at the end of the lists.</summary>
    /// <exception cref="ArgumentException">The name is empty or too long.</exception>
    public async Task<TodoList> CreateRoutineAsync(string name, string? icon = null, string? color = null)
    {
        var list = new TodoList { Name = CleanListName(name), Icon = CleanIcon(icon), Routine = [] };
        PaintNewList(list, color);
        _data.Lists.Add(list);
        await PersistAsync();
        return list;
    }

    /// <summary>The icon before a list's name (#294: any list); null or blank for none.</summary>
    public async Task SetListIconAsync(Guid listId, string? icon)
    {
        SavedList(listId).Icon = CleanIcon(icon);
        await PersistAsync();
    }

    /// <exception cref="ArgumentException">The name is empty or too long.</exception>
    public async Task<RoutineItem> AddRoutineItemAsync(Guid listId, string name, string? icon = null)
    {
        var item = new RoutineItem { Name = CleanName(name, RoutineItem.MaxNameLength), Icon = CleanIcon(icon) ?? "" };
        RoutineOf(listId).Add(item);
        await PersistAsync();
        return item;
    }

    /// <summary>A new element with a copy of another one's cares (a second plant cared for like the first).</summary>
    public async Task<RoutineItem> DuplicateRoutineItemAsync(Guid listId, Guid itemId)
    {
        var routine = RoutineOf(listId);
        var source = routine.FirstOrDefault(i => i.Id == itemId) ?? throw new KeyNotFoundException($"Element {itemId} not found.");
        var copy = CopyOf(source, Today);
        copy.Name = CleanName(source.Name + " 2", RoutineItem.MaxNameLength);
        routine.Insert(routine.IndexOf(source) + 1, copy);
        await PersistAsync();
        return copy;
    }

    /// <exception cref="ArgumentException">The name is empty or too long.</exception>
    public async Task SaveRoutineItemAsync(Guid listId, Guid itemId, string name, string? icon)
    {
        var item = RoutineItemOf(listId, itemId);
        item.Name = CleanName(name, RoutineItem.MaxNameLength);
        item.Icon = CleanIcon(icon) ?? "";
        Routines.Update(_data, Today, Now);
        await PersistAsync();
    }

    public async Task DeleteRoutineItemAsync(Guid listId, Guid itemId)
    {
        RoutineOf(listId).RemoveAll(i => i.Id == itemId);
        Routines.Update(_data, Today, Now);
        await PersistAsync();
    }

    /// <summary>Adds the care to the element, or saves it when it's already there; its to-do comes if it's due.</summary>
    /// <exception cref="ArgumentException">The name is empty or too long.</exception>
    public async Task SaveCareAsync(Guid listId, Guid itemId, RoutineCare care)
    {
        care.Name = CleanName(care.Name, RoutineCare.MaxNameLength);
        care.Every = Math.Clamp(care.Every, 1, RoutineCare.MaxEvery);
        care.Days = care.Repeat == CareRepeat.DaysOfMonth
            ? (care.Days ?? []).Where(d => d is >= 1 and <= 31).Distinct().Order().DefaultIfEmpty(1).ToList()
            : null;
        var cares = RoutineItemOf(listId, itemId).Cares;
        var index = cares.FindIndex(c => c.Id == care.Id);
        if (index < 0)
        {
            cares.Add(care);
        }
        else
        {
            cares[index] = care;
            // A change of rhythm: the open to-do waits for the new date.
            _data.Tasks.RemoveAll(t => t.CareId == care.Id && !t.IsDone);
        }

        Routines.Update(_data, Today, Now);
        await PersistAsync();
    }

    public async Task DeleteCareAsync(Guid listId, Guid itemId, Guid careId)
    {
        RoutineItemOf(listId, itemId).Cares.RemoveAll(c => c.Id == careId);
        Routines.Update(_data, Today, Now);
        await PersistAsync();
    }

    /// <summary>The care done today, due or not (watered early): its open to-do is checked, or a done one is added.</summary>
    public async Task CareDoneAsync(Guid careId)
    {
        var place = Routines.Find(_data, careId) ?? throw new KeyNotFoundException($"Care {careId} not found.");
        if (_data.Tasks.FirstOrDefault(t => t.CareId == careId && !t.IsDone) is { } open)
        {
            await SetTaskDoneAsync(open.Id, true);
            return;
        }

        _data.Tasks.Add(new TaskItem
        {
            Title = Routines.Title(place.Item, place.Care), ListId = place.List.Id, CareId = careId, DueDate = Today, CreatedAt = Now, DoneAt = Now,
        });
        await PersistAsync();
    }

    /// <summary>A plain to-do for an element (#296): it shows under the element and in Today until checked.</summary>
    /// <exception cref="ArgumentException">The title is empty or too long.</exception>
    public async Task<TaskItem> AddRoutineTodoAsync(Guid listId, Guid itemId, string title)
    {
        var item = RoutineItemOf(listId, itemId);
        var task = new TaskItem { Title = TaskValidator.CleanTitle(title), ListId = listId, RoutineItemId = item.Id, ViewIn = TodoList.TodayId, CreatedAt = Now };
        _data.Tasks.Add(task);
        await PersistAsync();
        return task;
    }

    /// <summary>An element's plain to-dos (#296): the open ones, and the ones checked today.</summary>
    public IReadOnlyList<TaskItem> RoutineTodos(Guid itemId) =>
        _data.Tasks.Where(t => t.RoutineItemId == itemId && (!t.IsDone || DateOnly.FromDateTime(t.DoneAt!.Value) == Today)).ToList();

    /// <summary>The element of a routine's to-do, plain (#296) or of a care (#291); null for any other item.</summary>
    public (TodoList List, RoutineItem Item)? RoutineItemOf(TaskItem task)
    {
        if (CareOf(task) is { } care)
        {
            return (care.List, care.Item);
        }

        return task.RoutineItemId is { } id && _data.Lists.FirstOrDefault(l => l.Id == task.ListId) is { Routine: { } routine } list
            && routine.FirstOrDefault(i => i.Id == id) is { } item ? (list, item) : null;
    }

    /// <summary>A routine shown in the calendar or not (#298).</summary>
    public async Task SetShowInCalendarAsync(Guid listId, bool show)
    {
        RequireOwnList(listId).ShowInCalendar = show;
        await PersistAsync();
    }

    /// <summary>
    /// The routines' tasks on a day (#298), for the routines shown in the calendar: done that day; due that day (open, or
    /// still open and late on today); or planned for a day to come.
    /// </summary>
    public IReadOnlyList<RoutineDay> RoutinesOn(DateOnly day)
    {
        var shown = Routines.Cares(_data).Where(c => c.List.ShowInCalendar).ToList();
        if (shown.Count == 0)
        {
            return [];
        }

        RollTodoDay();
        var today = Today;
        var result = new List<RoutineDay>();
        foreach (var place in shown)
        {
            var tasks = _data.Tasks.Where(t => t.CareId == place.Care.Id).ToList();
            if (tasks.Any(t => t.DoneAt is { } at && DateOnly.FromDateTime(at) == day))
            {
                result.Add(new RoutineDay(place, RoutineDayState.Done));
            }
            else if (day == today && tasks.Any(t => !t.IsDone && t.DueDate <= today))
            {
                result.Add(new RoutineDay(place, RoutineDayState.Due));
            }
            else if (day > today && Routines.Planned(place.Care, PlannedFrom(place.Care, today), day, day).Any())
            {
                result.Add(new RoutineDay(place, RoutineDayState.Planned));
            }
        }

        return result;
    }

    /// <summary>The next day a care is planned after today: its next, or once done today when it's due or late.</summary>
    private DateOnly PlannedFrom(RoutineCare care, DateOnly today) =>
        CareDates(care).Next is var next && next > today ? next : Routines.NextDue(care, today);

    /// <summary>The care of a routine's to-do (#291); null for any other item.</summary>
    public CarePlace? CareOf(TaskItem task) => task.CareId is { } id ? Routines.Find(_data, id) : null;

    /// <summary>When the care was last done, and when it's next due.</summary>
    public (DateOnly? LastDone, DateOnly Next) CareDates(RoutineCare care)
    {
        RollTodoDay();
        var last = Routines.LastDone(_data.Tasks, care.Id);
        var open = _data.Tasks.FirstOrDefault(t => t.CareId == care.Id && !t.IsDone);
        return (last, open?.DueDate ?? Routines.NextDue(care, last));
    }

    /// <summary>The open to-dos of a routine's cares that are due (in Today).</summary>
    public IReadOnlyList<TaskItem> DueCares(Guid listId)
    {
        RollTodoDay();
        return _data.Tasks.Where(t => t.ListId == listId && t.CareId is not null && !t.IsDone && t.DueDate <= Today).ToList();
    }

    internal static RoutineItem CopyOf(RoutineItem source, DateOnly start) => new()
    {
        Name = source.Name,
        Icon = source.Icon,
        Cares = source.Cares.Select(c => new RoutineCare
        {
            Name = c.Name, Repeat = c.Repeat, Every = c.Every, Days = c.Days?.ToList(), StartDate = start,
        }).ToList(),
    };

    private List<RoutineItem> RoutineOf(Guid listId)
    {
        var list = RequireOwnList(listId);
        RequireUnlocked(list);
        return list.Routine ?? throw new InvalidOperationException($"“{list.Name}” is not a routine.");
    }

    private RoutineItem RoutineItemOf(Guid listId, Guid itemId) =>
        RoutineOf(listId).FirstOrDefault(i => i.Id == itemId) ?? throw new KeyNotFoundException($"Element {itemId} not found.");

    private static string CleanName(string name, int max)
    {
        var clean = name?.Trim() ?? "";
        if (clean.Length == 0)
        {
            throw new ArgumentException("A name is needed.", nameof(name));
        }

        return clean.Length > max ? clean[..max].TrimEnd() : clean;
    }

    private static string? CleanIcon(string? icon) => string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
}

/// <summary>A routine's task on a day of the calendar (#298).</summary>
public sealed record RoutineDay(CarePlace Place, RoutineDayState State);

public enum RoutineDayState
{
    Done,
    Due,
    Planned,
}
