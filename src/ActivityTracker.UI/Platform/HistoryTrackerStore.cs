using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Services;

namespace ActivityTracker.UI.Platform;

/// <summary>
/// Saves the tracker data like <see cref="KeyValueTrackerStore"/>, and before the first change of each day keeps the
/// data as it was in a daily restore point (#44): "restore yesterday". A failing restore point never stops the save.
/// </summary>
public sealed class HistoryTrackerStore(KeyValueTrackerStore inner, RestorePointStore points, TimeProvider time, IDiagnosticLog? log = null) : ITrackerStore
{
    private DateOnly _checked;

    public Task<string?> LoadAsync() => inner.LoadAsync();

    public async Task SaveAsync(string json)
    {
        var now = time.GetLocalNow().DateTime;
        var today = DateOnly.FromDateTime(now);
        if (_checked != today)
        {
            try
            {
                var previous = await inner.LoadAsync();
                if (string.IsNullOrWhiteSpace(previous))
                {
                    _checked = today; // a new app: nothing to go back to
                }
                else if (previous != json)
                {
                    if (RestorePoints.NeedsDaily(await points.ListAsync(), today))
                    {
                        await points.AddAsync(previous, RestorePointKind.Daily, now);
                        log?.Info("restore", "Daily restore point saved");
                    }

                    _checked = today;
                }
            }
            catch (Exception ex)
            {
                _checked = today; // tried once today; the data itself must still be saved
                Console.Error.WriteLine($"Daily restore point failed: {ex.Message}");
                log?.Warn("restore", "Daily restore point failed", ex);
            }
        }

        await inner.SaveAsync(json);
    }
}
