using System.Text.Json.Nodes;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Sync;

/// <summary>
/// Lets devices on different app versions sync (#222): the fields this app doesn't know (added by a newer one) are kept
/// as they are and passed on, so an older app only merges what it knows and never drops the rest.
/// </summary>
public static class UnknownFields
{
    /// <summary>
    /// Reads synced data: the fields this app knows as it reads them (older data upgraded), plus the ones it doesn't know, as they are.
    /// </summary>
    /// <exception cref="FormatException">The data is invalid or its format is newer than this app's.</exception>
    public static JsonObject Read(string json)
    {
        JsonObject raw;
        try
        {
            raw = JsonNode.Parse(json) as JsonObject ?? throw new FormatException("The data is not a valid Activity Tracker export.");
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new FormatException("The data is not a valid Activity Tracker export.", ex);
        }

        TrackerMigrations.Upgrade(raw);
        var known = Known(raw);
        var full = (JsonObject)known.DeepClone();
        Graft(full, raw, known);
        return full;
    }

    /// <summary>
    /// This app's <paramref name="export"/>, plus the fields it doesn't know from the <paramref name="sources"/>
    /// (read with <see cref="Read"/>); the first source that has a field gives its value.
    /// </summary>
    public static JsonObject Keep(string export, params JsonObject?[] sources)
    {
        var target = JsonNode.Parse(export)!.AsObject();
        foreach (var source in sources)
        {
            if (source is not null)
            {
                Graft(target, source, Known(source));
            }
        }

        return target;
    }

    /// <summary>Only the fields this app knows, as it writes them.</summary>
    private static JsonObject Known(JsonObject json) =>
        JsonNode.Parse(TrackerJson.Serialize(TrackerJson.Deserialize(json.ToJsonString())))!.AsObject();

    /// <summary>Copies onto <paramref name="target"/> the fields of <paramref name="raw"/> that <paramref name="known"/> lacks.</summary>
    private static void Graft(JsonNode? target, JsonNode? raw, JsonNode? known)
    {
        if (target is JsonObject t && raw is JsonObject r && known is JsonObject k)
        {
            foreach (var (key, value) in r.ToList())
            {
                if (value is null)
                {
                    continue;
                }

                if (!k.ContainsKey(key))
                {
                    if (!t.ContainsKey(key))
                    {
                        t[key] = value.DeepClone();
                    }
                }
                else if (t[key] is { } inner)
                {
                    Graft(inner, value, k[key]);
                }
            }
        }
        else if (target is JsonArray ta && raw is JsonArray ra && known is JsonArray ka && HasIds(ta) && HasIds(ra) && HasIds(ka))
        {
            var rawItems = ById(ra);
            var knownItems = ById(ka);
            foreach (var item in ta)
            {
                var id = Id(item);
                if (rawItems.TryGetValue(id, out var rawItem) && knownItems.TryGetValue(id, out var knownItem))
                {
                    Graft(item, rawItem, knownItem);
                }
            }
        }
    }

    private static bool HasIds(JsonArray array) =>
        array.All(item => item is JsonObject o && o["id"] is JsonValue);

    private static string Id(JsonNode? item) => item!["id"]!.ToJsonString();

    private static Dictionary<string, JsonNode> ById(JsonArray array)
    {
        var items = new Dictionary<string, JsonNode>();
        foreach (var item in array)
        {
            items.TryAdd(Id(item), item!);
        }

        return items;
    }
}
