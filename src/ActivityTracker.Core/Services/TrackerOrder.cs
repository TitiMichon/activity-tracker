using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The order of the trackers, changed by drag and drop in the Track tab (#111) and used on Today too. Only the active
/// trackers move: the activities and the inactive trackers keep their places.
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
    public static IReadOnlyList<Activity> Reorder(IReadOnlyList<Activity> ordered, Guid id, int to)
    {
        static bool Movable(Activity a) => a.IsTracker && !a.Archived;

        var trackers = ordered.Where(Movable).ToList();
        var from = trackers.FindIndex(a => a.Id == id);
        if (from < 0)
        {
            return ordered;
        }

        using var moved = Move(trackers, from, to).GetEnumerator();
        return [.. ordered.Select(a => Movable(a) && moved.MoveNext() ? moved.Current : a)];
    }
}
