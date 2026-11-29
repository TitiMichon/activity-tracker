using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.UI.Services;

/// <summary>
/// Restore points (#44): checkpoints made by the user, safety points before data is replaced, and restoring one
/// (the current data is kept as a point first, so a restore can be undone). Daily points are made by
/// <see cref="HistoryTrackerStore"/>.
/// </summary>
public sealed class RestorePointService(TrackerService tracker, RestorePointStore store)
{
    public event Action? Changed;

    public Task<IReadOnlyList<RestorePoint>> ListAsync() => store.ListAsync();

    /// <summary>Saves the current data as a checkpoint, optionally named.</summary>
    public async Task<RestorePoint> CreateCheckpointAsync(string? label = null)
    {
        var point = await store.AddAsync(tracker.Export(), RestorePointKind.Manual, tracker.Now, label);
        Changed?.Invoke();
        return point;
    }

    /// <summary>
    /// Keeps the current data before it is replaced (import, restore, delete all). Best effort: returns null when it
    /// could not be saved, which must not block what the user asked for.
    /// </summary>
    public async Task<RestorePoint?> SaveBeforeAsync(RestorePointKind kind)
    {
        try
        {
            var point = await store.AddAsync(tracker.Export(), kind, tracker.Now);
            Changed?.Invoke();
            return point;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.Error.WriteLine($"Restore point before {kind} failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Replaces the data with a restore point. Returns the point holding the data as it was just before (to undo),
    /// or null if it could not be saved.
    /// </summary>
    /// <exception cref="FormatException">The point is gone, damaged or from a newer version of the app; nothing changed.</exception>
    public async Task<RestorePoint?> RestoreAsync(Guid id)
    {
        var json = await store.LoadAsync(id);
        TrackerJson.Deserialize(json); // fails before anything is replaced
        var before = await SaveBeforeAsync(RestorePointKind.BeforeRestore);
        await tracker.ImportAsync(json);
        Changed?.Invoke();
        return before;
    }
}
