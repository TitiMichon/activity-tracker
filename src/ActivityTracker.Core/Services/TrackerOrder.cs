using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The order of the trackers and the activities, changed by drag and drop in the Track tab (#111) and the Activities
/// tab (#119), and used everywhere they are listed. Only the items of the list being sorted move: the others keep
/// their places.
/// </summary>
public static class TrackerOrder
{
    /// <summary>The items with the one at <paramref name="from"/> moved to <paramref name="to"/> (clamped to the list).</summary>
    public static IReadOnlyList<T> Move<T>(IReadOnlyList<T> items, int from, int to)
    {
        if (from < 0 || from >= items.Count)
        {
            return items;
        }

        var list = items.ToList();
        var item = list[from];
        list.RemoveAt(from);
        list.Insert(Math.Clamp(to, 0, list.Count), item);
        return list;
    }

    /// <summary>
    /// Every activity, in order, once the active tracker <paramref name="id"/> is moved to the position
    /// <paramref name="to"/> among the active trackers. The other activities keep their places.
    /// </summary>
    public static IReadOnlyList<Activity> Reorder(IReadOnlyList<Activity> ordered, Guid id, int to) =>
        Reorder(ordered, id, to, a => a.IsTracker && !a.Archived);

    /// <summary>
    /// Every activity, in order, once <paramref name="id"/> is moved to the position <paramref name="to"/> among the
    /// <paramref name="movable"/> ones (the list being sorted). The others keep their places; an item that is not
    /// movable does not move.
    /// </summary>
    public static IReadOnlyList<Activity> Reorder(IReadOnlyList<Activity> ordered, Guid id, int to, Func<Activity, bool> movable)
    {
        var items = ordered.Where(movable).ToList();
        var from = items.FindIndex(a => a.Id == id);
        if (from < 0)
        {
            return ordered;
        }

        using var moved = Move(items, from, to).GetEnumerator();
        return [.. ordered.Select(a => movable(a) && moved.MoveNext() ? moved.Current : a)];
    }
}
