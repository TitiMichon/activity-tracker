using System.Text.Json.Nodes;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Sync;

/// <summary>
/// Merges two versions of the data that came from the same synced copy (#212, sync #49): a three-way merge of their JSON.
/// Each part takes the side that changed it; when both sides changed the same value, the newer side wins.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Objects merge property by property, so two settings changed on two devices are both kept.</item>
/// <item>Lists of objects with an <c>id</c> (activities, entries, to-dos, lists, subtasks, options) merge item by item.
/// An item new on one side is added. An item deleted on one side is deleted, unless the other side edited it: then
/// it is kept, as losing an edit is worse than seeing a deleted item again.</item>
/// <item>Other lists and values are taken whole.</item>
/// <item><c>upgrades</c> keeps the upgrades done on either side, so none is applied twice.</item>
/// </list>
/// Nothing has to be recorded at each change: only the last synced copy is kept.
/// </remarks>
public static class DataMerge
{
    /// <summary>Merges the data of this device and of the other one, from the copy both last synced.</summary>
    /// <param name="synced">The last synced copy; null before the first sync, when both are only put together.</param>
    /// <param name="local">This device's data.</param>
    /// <param name="remote">The other device's data.</param>
    /// <param name="localIsNewer">When both changed the same value, whether this device's change wins.</param>
    public static TrackerData Merge(TrackerData? synced, TrackerData local, TrackerData remote, bool localIsNewer)
    {
        var merged = Merge(
            synced is null ? null : ToNode(synced),
            ToNode(local),
            ToNode(remote),
            localIsNewer);
        return TrackerJson.Deserialize(merged?.ToJsonString() ?? "{}");
    }

    /// <summary>The three-way merge of JSON values; null stands for a missing value.</summary>
    public static JsonNode? Merge(JsonNode? synced, JsonNode? local, JsonNode? remote, bool localIsNewer)
    {
        if (Same(local, remote) || Same(synced, remote))
        {
            return Copy(local);
        }

        if (Same(synced, local))
        {
            return Copy(remote);
        }

        // Both changed it.
        if (local is JsonObject l && remote is JsonObject r)
        {
            return MergeObjects(synced as JsonObject, l, r, localIsNewer);
        }

        if (local is JsonArray la && remote is JsonArray ra && HasIds(la) && HasIds(ra) && (synced is not JsonArray sa || HasIds(sa)))
        {
            return MergeItems(synced as JsonArray, la, ra, localIsNewer);
        }

        return Copy(localIsNewer ? local : remote);
    }

    private static JsonObject MergeObjects(JsonObject? synced, JsonObject local, JsonObject remote, bool localIsNewer)
    {
        var merged = new JsonObject();
        foreach (var key in local.Select(p => p.Key).Union(remote.Select(p => p.Key)))
        {
            var s = synced?[key];
            var value = key == "upgrades" && local[key] is JsonArray lu && remote[key] is JsonArray ru
                ? Union(lu, ru)
                : Merge(s, local[key], remote[key], localIsNewer);
            if (value is not null)
            {
                merged[key] = value;
            }
        }

        return merged;
    }

    private static JsonArray MergeItems(JsonArray? synced, JsonArray local, JsonArray remote, bool localIsNewer)
    {
        var s = ById(synced);
        var l = ById(local);
        var r = ById(remote);

        // The order of the side that changed it (lists can be reordered), then the items only the other side has.
        var localOrder = local.Select(Id).ToList();
        var remoteOrder = remote.Select(Id).ToList();
        var syncedOrder = synced?.Select(Id).ToList() ?? [];
        var remoteReordered = !Common(remoteOrder, syncedOrder).SequenceEqual(Common(syncedOrder, remoteOrder));
        var localReordered = !Common(localOrder, syncedOrder).SequenceEqual(Common(syncedOrder, localOrder));
        var (first, second) = remoteReordered && !localReordered ? (remoteOrder, localOrder) : (localOrder, remoteOrder);

        var firstIds = first.ToHashSet();
        var merged = new JsonArray();
        foreach (var id in first.Concat(second.Where(id => !firstIds.Contains(id))).Distinct())
        {
            s.TryGetValue(id, out var was);
            l.TryGetValue(id, out var mine);
            r.TryGetValue(id, out var theirs);

            JsonNode? item;
            if (was is not null && mine is null && theirs is not null)
            {
                item = Same(was, theirs) ? null : Copy(theirs); // deleted here: gone, unless edited there
            }
            else if (was is not null && theirs is null && mine is not null)
            {
                item = Same(was, mine) ? null : Copy(mine); // deleted there: gone, unless edited here
            }
            else
            {
                item = Merge(was, mine, theirs, localIsNewer);
            }

            if (item is not null)
            {
                merged.Add(item);
            }
        }

        return merged;
    }

    private static JsonArray Union(JsonArray local, JsonArray remote)
    {
        var merged = new JsonArray();
        foreach (var value in local.Concat(remote))
        {
            if (!merged.Any(m => Same(m, value)))
            {
                merged.Add(Copy(value));
            }
        }

        return merged;
    }

    private static bool HasIds(JsonArray array) =>
        array.All(item => item is JsonObject o && o["id"] is JsonValue);

    private static string Id(JsonNode? item) => item!["id"]!.ToJsonString();

    private static Dictionary<string, JsonNode> ById(JsonArray? array)
    {
        var items = new Dictionary<string, JsonNode>();
        foreach (var item in array ?? [])
        {
            items.TryAdd(Id(item), item!);
        }

        return items;
    }

    /// <summary>The ids of <paramref name="order"/> that <paramref name="other"/> also has, in the order of the first.</summary>
    private static IEnumerable<string> Common(List<string> order, List<string> other)
    {
        var ids = other.ToHashSet();
        return order.Where(ids.Contains);
    }

    private static bool Same(JsonNode? a, JsonNode? b) => JsonNode.DeepEquals(a, b);

    private static JsonNode? Copy(JsonNode? node) => node?.DeepClone();

    private static JsonNode ToNode(TrackerData data) => JsonNode.Parse(TrackerJson.Serialize(data))!;
}
