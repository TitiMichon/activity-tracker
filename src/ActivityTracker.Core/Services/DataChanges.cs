using System.Text.Json;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Services;

/// <summary>A few words on what one change of the data was, for the change history (#128): "Mood logged", "Task added".</summary>
public static class DataChanges
{
    /// <summary>
    /// Whether only the app's own notes changed, not the user's data: the shop's items seen (#269, #272). No change to
    /// undo then.
    /// </summary>
    public static bool OnlyNotes(TrackerData before, TrackerData after)
    {
        static string WithoutNotes(TrackerData data)
        {
            var copy = TrackerJson.Clone(data);
            if (copy.Shop is { } shop)
            {
                shop.Seen = null;
                if (shop is { Bought.Count: 0, Bonus: 0, BonusXp: 0, Shown.Count: 0 })
                {
                    copy.Shop = null; // made only to hold the items seen
                }
            }

            return TrackerJson.Serialize(copy);
        }

        return WithoutNotes(before) == WithoutNotes(after);
    }

    /// <summary>The change from <paramref name="before"/> to <paramref name="after"/>, in a few words.</summary>
    public static string Describe(TrackerData before, TrackerData after)
    {
        var addedEntries = Added(before.Entries, after.Entries, e => e.Id);
        var removedEntries = Added(after.Entries, before.Entries, e => e.Id);
        var addedTasks = Added(before.Tasks, after.Tasks, t => t.Id);
        var removedTasks = Added(after.Tasks, before.Tasks, t => t.Id);
        var addedActivities = Added(before.Activities, after.Activities, a => a.Id);
        var removedActivities = Added(after.Activities, before.Activities, a => a.Id);

        if (addedEntries.Count + removedEntries.Count + addedTasks.Count + removedTasks.Count
            + addedActivities.Count + removedActivities.Count > 3)
        {
            return "Many changes";
        }

        string Name(Guid id) => (after.Activities.FirstOrDefault(a => a.Id == id) ?? before.Activities.FirstOrDefault(a => a.Id == id))?.Name ?? "Entry";

        if (addedActivities.Count > 0)
        {
            return $"{addedActivities[0].Name} added";
        }

        if (removedActivities.Count > 0)
        {
            return $"{removedActivities[0].Name} deleted";
        }

        if (addedEntries.Count > 0)
        {
            return $"{Name(addedEntries[0].ActivityId)} logged";
        }

        if (removedEntries.Count > 0)
        {
            return $"{Name(removedEntries[0].ActivityId)} entry removed";
        }

        if (addedTasks.Count > 0)
        {
            return $"Task added: {addedTasks[0].Title}";
        }

        if (removedTasks.Count > 0)
        {
            return $"Task deleted: {removedTasks[0].Title}";
        }

        if (before.Settings.Theme != after.Settings.Theme)
        {
            return after.Settings.Theme is null ? "Theme removed" : "Theme";
        }

        if (before.Settings.Look != after.Settings.Look || !Same(before.Settings.MyColors, after.Settings.MyColors))
        {
            return $"Colors: {ColorPresets.Find(after.Settings.Look)?.Name ?? "My colors"}";
        }

        if (Changed(before.Entries, after.Entries, e => e.Id, SameEntry) is { } entry)
        {
            return $"{Name(entry.ActivityId)} entry edited";
        }

        if (Changed(before.Tasks, after.Tasks, t => t.Id, Same) is { } task)
        {
            var old = before.Tasks.First(t => t.Id == task.Id);
            return old.IsDone != task.IsDone ? $"Task {(task.IsDone ? "done" : "reopened")}: {task.Title}" : $"Task edited: {task.Title}";
        }

        if (Changed(before.Activities, after.Activities, a => a.Id, Same) is { } activity)
        {
            return $"{activity.Name} edited";
        }

        if (!Same(before.Notes, after.Notes))
        {
            return "Day note";
        }

        return !Same(before.Settings, after.Settings) ? "Settings" : "Change";
    }

    private static List<T> Added<T>(IEnumerable<T> before, IEnumerable<T> after, Func<T, Guid> id)
    {
        var known = before.Select(id).ToHashSet();
        return after.Where(x => !known.Contains(id(x))).ToList();
    }

    /// <summary>The first item kept with another content.</summary>
    private static T? Changed<T>(IReadOnlyList<T> before, IReadOnlyList<T> after, Func<T, Guid> id, Func<T, T, bool> same)
        where T : class
    {
        var old = before.GroupBy(id).ToDictionary(g => g.Key, g => g.First());
        return after.FirstOrDefault(x => old.TryGetValue(id(x), out var previous) && !same(previous, x));
    }

    // Entries are many: compared field by field rather than serialized.
    private static bool SameEntry(Entry a, Entry b) =>
        a.ActivityId == b.ActivityId && a.Timestamp == b.Timestamp && a.Value == b.Value && a.OptionId == b.OptionId
        && a.Note == b.Note && a.Icon == b.Icon && a.Color == b.Color;

    private static bool Same<T>(T a, T b) =>
        JsonSerializer.Serialize(a, TrackerJson.Options) == JsonSerializer.Serialize(b, TrackerJson.Options);
}
