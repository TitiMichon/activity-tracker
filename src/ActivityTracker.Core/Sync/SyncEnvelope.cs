using System.Text.Json;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Sync;

/// <summary>
/// What a device puts in the mailbox (#214), before it is encrypted: the app version that wrote it, when its newest
/// change was made (the newer side wins when both changed the same value) and the data, compressed.
/// </summary>
public sealed record SyncEnvelope(string App, DateTime ChangedAt, string Data)
{
    public static SyncEnvelope Of(string json, string app, DateTime changedAt) => new(app, changedAt, RestorePoints.Compress(json));

    /// <summary>The data's JSON.</summary>
    public string Json => RestorePoints.Decompress(Data);

    public string Serialize() => JsonSerializer.Serialize(this, TrackerJson.Options);

    /// <summary>Null when the text is not an envelope.</summary>
    public static SyncEnvelope? Parse(string? text)
    {
        try
        {
            return string.IsNullOrEmpty(text) ? null : JsonSerializer.Deserialize<SyncEnvelope>(text, TrackerJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Whether the data comes from a newer app than <paramref name="mine"/>, which might drop what it doesn't know.</summary>
    public bool IsNewerThan(string mine) =>
        SemVersion.TryParse(App, out var theirs) && SemVersion.TryParse(mine, out var own) &&
        (theirs.Major, theirs.Minor, theirs.Patch).CompareTo((own.Major, own.Minor, own.Patch)) > 0;
}
