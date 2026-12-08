using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.UI.Services;

/// <summary>
/// The change history (#128): the data before each of the last changes is kept by <see cref="HistoryTrackerStore"/>;
/// this lists the changes, undoes them and names the big ones (a restored backup, a reset).
/// </summary>
public sealed class RestorePointService(TrackerService tracker, RestorePointStore store, ITrackerStore? trackerStore = null, IDiagnosticLog? log = null)
{
    public event Action? Changed;

    /// <summary>The last changes, newest first.</summary>
    public async Task<IReadOnlyList<RestorePoint>> ListAsync() => (await store.ListAsync()).Take(RestorePoints.HistorySize).ToList();

    /// <summary>Replaces the data with a backup file (Settings → Restore backup).</summary>
    /// <exception cref="FormatException">The file is not a valid backup; nothing changed.</exception>
    public async Task ImportAsync(string json)
    {
        TrackerJson.Deserialize(json); // an invalid file changes nothing
        Name("Backup restored");
        await tracker.ImportAsync(json);
        Changed?.Invoke();
    }

    /// <summary>Replaces the data with the one synced from another device (#214); the history keeps the previous one, to undo.</summary>
    public async Task ApplySyncAsync(string json)
    {
        Name("Synced from another device");
        await tracker.ImportAsync(json);
        Changed?.Invoke();
    }

    /// <summary>Deletes all the data (Settings → Reset all data); the history keeps it, to undo.</summary>
    public async Task ClearAsync()
    {
        Name("Data reset");
        await tracker.ClearAsync();
        Changed?.Invoke();
    }

    /// <summary>Goes back to the data as it was before a change (and so before every later one). Itself a change, so it can be undone.</summary>
    /// <exception cref="FormatException">The point is gone, damaged or from a newer version of the app; nothing changed.</exception>
    public async Task UndoAsync(Guid id)
    {
        var json = await store.LoadAsync(id);
        TrackerJson.Deserialize(json); // fails before anything is replaced
        Name("Undo");
        await tracker.ImportAsync(json);
        log?.Info("restore", "Change undone");
        Changed?.Invoke();
    }

    private void Name(string label) => (trackerStore as HistoryTrackerStore)?.NameNextChange(label);
}
