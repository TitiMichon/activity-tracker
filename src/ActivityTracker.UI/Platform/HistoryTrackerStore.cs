using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Services;

namespace ActivityTracker.UI.Platform;

/// <summary>
/// Saves the tracker data like <see cref="KeyValueTrackerStore"/>, and before each change keeps the data as it was in
/// the change history (#128): the last <see cref="RestorePoints.HistorySize"/> changes can be undone. A failing history
/// never stops the save.
/// </summary>
public sealed class HistoryTrackerStore(KeyValueTrackerStore inner, RestorePointStore points, TimeProvider time, IDiagnosticLog? log = null) : ITrackerStore
{
    // The data as last saved or loaded, and read: each change then reads only the new data.
    private string? _last;
    private TrackerData? _lastData;
    private string? _nextLabel;

    public async Task<string?> LoadAsync()
    {
        var json = await inner.LoadAsync();
        _last = json;
        _lastData = null;
        return json;
    }

    /// <summary>Names the next change in the history ("Undo", "Backup restored") instead of describing it.</summary>
    public void NameNextChange(string label) => _nextLabel = label;

    public async Task SaveAsync(string json)
    {
        var label = _nextLabel;
        _nextLabel = null;
        TrackerData? data = null;
        try
        {
            var previous = _last ?? await inner.LoadAsync();
            if (!string.IsNullOrWhiteSpace(previous) && previous != json)
            {
                var before = _lastData ?? TrackerJson.Deserialize(previous);
                data = TrackerJson.Deserialize(json);
                if (!DataChanges.OnlyNotes(before, data)) // the shop's items seen are no change to undo (#272)
                {
                    await points.AddAsync(previous, RestorePointKind.Change, time.GetLocalNow().DateTime, label ?? DataChanges.Describe(before, data), before);
                }
            }
        }
        catch (Exception ex)
        {
            // The data itself must still be saved.
            Console.Error.WriteLine($"Change history failed: {ex.Message}");
            log?.Warn("restore", "Change history failed", ex);
        }

        await inner.SaveAsync(json);
        _last = json;
        _lastData = data;
    }
}
