using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;

namespace ActivityTracker.UI.Platform;

/// <summary>
/// Restore points (#44) in the platform's key-value storage: a small index of every point, and the compressed data of
/// each point under its own key, so listing them never reads the data. The history stays within
/// <see cref="RestorePoints.Keep"/>'s limits.
/// </summary>
public sealed class RestorePointStore(IKeyValueStorage storage)
{
    public const string IndexKey = "activity-tracker:restore-points";
    public const string DataKeyPrefix = "activity-tracker:restore-point:";

    private const int StorageFullRetries = 3;

    public static string DataKey(Guid id) => DataKeyPrefix + id.ToString("N");

    /// <summary>Newest first.</summary>
    public async Task<IReadOnlyList<RestorePoint>> ListAsync() =>
        RestorePoints.ParseIndex(await storage.GetAsync(IndexKey)).OrderByDescending(p => p.CreatedAt).ToList();

    /// <summary>
    /// Saves the data as a new point and removes the points the history no longer keeps. When the newest point already
    /// has this data (and this is not a checkpoint asked by the user), it is returned instead of saving a copy.
    /// </summary>
    public async Task<RestorePoint> AddAsync(string json, RestorePointKind kind, DateTime now, string? label = null)
    {
        var points = (await ListAsync()).ToList();
        var point = RestorePoints.Describe(json, kind, now, label);
        if (kind != RestorePointKind.Manual && points.FirstOrDefault() is { } newest && newest.Hash == point.Hash)
        {
            return newest;
        }

        var stored = RestorePoints.Compress(json);
        point.Size = stored.Length;
        points.Insert(0, point);
        var keep = RestorePoints.Keep(points, now).ToList();

        // The storage may be full (the browser has a small quota): make room with the oldest points and try again.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await storage.SetAsync(DataKey(point.Id), stored);
                break;
            }
            catch (Exception) when (attempt < StorageFullRetries && OldestRemovable(keep, point) is { } old)
            {
                keep.Remove(old);
                await storage.RemoveAsync(DataKey(old.Id));
            }
        }

        await storage.SetAsync(IndexKey, RestorePoints.FormatIndex(keep));
        foreach (var dropped in points.Where(p => !keep.Contains(p)))
        {
            await storage.RemoveAsync(DataKey(dropped.Id));
        }

        return point;
    }

    /// <summary>The data saved in a point.</summary>
    /// <exception cref="FormatException">The point is gone or damaged.</exception>
    public async Task<string> LoadAsync(Guid id) =>
        RestorePoints.Decompress(await storage.GetAsync(DataKey(id)) ?? throw new FormatException("This restore point is no longer available."));

    private static RestorePoint? OldestRemovable(List<RestorePoint> keep, RestorePoint added) =>
        keep.Where(p => p != added).OrderBy(p => p.Kind == RestorePointKind.Manual).ThenBy(p => p.CreatedAt).FirstOrDefault();
}
