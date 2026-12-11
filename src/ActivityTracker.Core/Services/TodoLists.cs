using System.Text;
using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>The to-do lists of the Todo tab (#129): their order, their items, the midnight change and the CSV export.</summary>
public static class TodoLists
{
    public const string TodayName = "Today";

    public const string BacklogName = "Backlog";

    /// <summary>Today, Backlog (with their colors when saved), then the lists the user made, in their order.</summary>
    public static IReadOnlyList<TodoList> All(IEnumerable<TodoList> saved)
    {
        var lists = saved.ToList();
        var today = lists.FirstOrDefault(l => l.Id == TodoList.TodayId) ?? new TodoList { Id = TodoList.TodayId };
        var backlog = lists.FirstOrDefault(l => l.Id == TodoList.BacklogId) ?? new TodoList { Id = TodoList.BacklogId };
        today.Name = TodayName;
        backlog.Name = BacklogName;
        return [today, backlog, .. lists.Where(l => !TodoList.IsBuiltIn(l.Id))];
    }

    /// <summary>
    /// What a list shows: Today's and Backlog's own rules (<see cref="TodayTasks"/>, <see cref="Backlog"/>), and for the other
    /// lists every item, checked or not. All in <see cref="Ordered"/>'s order (#327).
    /// </summary>
    public static IReadOnlyList<TaskItem> Items(IEnumerable<TaskItem> tasks, Guid listId, DateOnly today) =>
        listId == TodoList.TodayId ? TodayTasks.For(tasks, today)
        : listId == TodoList.BacklogId ? Backlog.For(tasks, today)
        : Ordered(tasks.Where(t => t.ListId == listId));

    /// <summary>
    /// Unchecked items first, the newest on top (the add field is above them, #327); checked ones below, in the order they
    /// were checked.
    /// </summary>
    public static IReadOnlyList<TaskItem> Ordered(IEnumerable<TaskItem> tasks) =>
        tasks.Select((t, i) => (Task: t, Index: i))
            .OrderBy(x => x.Task.IsDone)
            .ThenByDescending(x => x.Task.IsDone ? default : x.Task.CreatedAt)
            .ThenByDescending(x => x.Task.IsDone ? 0 : x.Index)
            .ThenBy(x => x.Task.DoneAt)
            .Select(x => x.Task)
            .ToList();

    /// <summary>
    /// The change of day, once per day (<see cref="TodoSettings.LastDay"/>): views of checked items go (their list keeps them
    /// checked, and unchecking them later does not bring them back), and with <see cref="TodayAtMidnight.ToBacklog"/> the
    /// items still unchecked in Today go to Backlog. Nothing moves the first time it runs. True when something changed.
    /// </summary>
    public static bool Rollover(TrackerData data, DateOnly today)
    {
        var settings = data.Settings.Todo;
        if (settings.LastDay == today)
        {
            return false;
        }

        var firstTime = settings.LastDay is null;
        settings.LastDay = today;
        if (firstTime)
        {
            return true;
        }

        foreach (var task in data.Tasks)
        {
            if (task.IsDone && DateOnly.FromDateTime(task.DoneAt!.Value) < today)
            {
                task.ViewIn = null;
            }
            else if (!task.IsDone && settings.AtMidnight == TodayAtMidnight.ToBacklog)
            {
                if (task.ListId == TodoList.TodayId)
                {
                    task.ListId = TodoList.BacklogId;
                }
                else if (task.ViewIn == TodoList.TodayId)
                {
                    task.ViewIn = TodoList.BacklogId;
                }
            }
        }

        return true;
    }

    /// <summary>The list as CSV: one line per item, with whether it is done, its date, its activity and its subtasks.</summary>
    public static string Csv(IEnumerable<TaskItem> items, Func<Guid, Activity?> activity)
    {
        var csv = new StringBuilder("Done,Item,Date,Activity,Subtasks\r\n");
        foreach (var item in items)
        {
            var subtasks = string.Join(" | ", item.Subtasks.Select(s => (s.Done ? "[x] " : "[ ] ") + s.Title));
            var activityName = item.ActivityId is { } id ? activity(id)?.Name : null;
            csv.Append(item.IsDone ? "yes" : "no").Append(',')
                .Append(Field(item.Title)).Append(',')
                .Append(item.DueDate?.ToString("yyyy-MM-dd")).Append(',')
                .Append(Field(activityName)).Append(',')
                .Append(Field(subtasks)).Append("\r\n");
        }

        return csv.ToString();
    }

    /// <summary>"Holiday-list.csv": the list name without the characters files cannot have.</summary>
    public static string CsvFileName(string listName)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|']).ToHashSet();
        var name = new string(listName.Trim().Select(c => invalid.Contains(c) || char.IsWhiteSpace(c) ? '-' : c).ToArray()).Trim('-');
        return $"{(name.Length == 0 ? "list" : name)}.csv";
    }

    /// <summary>A CSV field: quoted when it has a comma, a quote or a line break, and never read as a formula.</summary>
    private static string Field(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        if (value[0] is '=' or '+' or '-' or '@')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
