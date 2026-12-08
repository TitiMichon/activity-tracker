using System.Text.Json;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.UI.Services;

/// <summary>
/// Feeds the Steps trackers (#193) from the phone's step counter: when the app opens and while it is open, the steps
/// walked since the last reading go to today. Steps walked while the app wasn't opened count on the day it opens next
/// (the counter only gives a total, not when the steps were taken).
/// </summary>
public sealed class StepSync(TrackerService tracker, IStepCounter counter, IKeyValueStorage storage)
{
    /// <summary>Where the last reading is kept, between two runs of the app.</summary>
    public const string ReadingKey = "step-counter";

    private readonly SemaphoreSlim _gate = new(1, 1);

    public bool IsSupported => counter.IsSupported;

    public bool HasAccess => counter.HasAccess;

    public Task<bool> RequestAccessAsync() => counter.RequestAccessAsync();

    /// <summary>The active Steps trackers.</summary>
    public IReadOnlyList<Activity> StepTrackers() => tracker.Trackers().Where(t => t.IsSteps).ToList();

    /// <summary>Reads the counter and adds the steps since the last reading to every active Steps tracker.</summary>
    public async Task SyncAsync()
    {
        if (!counter.IsSupported || !counter.HasAccess || !tracker.IsLoaded)
        {
            return;
        }

        var trackers = StepTrackers();
        if (trackers.Count == 0)
        {
            return;
        }

        await _gate.WaitAsync();
        try
        {
            if (await counter.ReadAsync() is not { } now)
            {
                return;
            }

            var steps = StepCounting.Since(await LastAsync(), now);
            await storage.SetAsync(ReadingKey, JsonSerializer.Serialize(now));
            foreach (var t in trackers)
            {
                await tracker.AddStepsAsync(t.Id, steps);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<StepReading?> LastAsync()
    {
        try
        {
            return await storage.GetAsync(ReadingKey) is { } json ? JsonSerializer.Deserialize<StepReading>(json) : null;
        }
        catch (JsonException)
        {
            return null; // counting starts again from now
        }
    }
}
