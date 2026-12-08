using System.Text.Json;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.UI.Services;

/// <summary>
/// Feeds the Steps activity (#193, an activity since #198) from the phone's step counter: when the app opens and while it is open, the steps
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

    /// <summary>The active Steps activities.</summary>
    public IReadOnlyList<Activity> StepActivities() => tracker.ActiveActivities.Where(a => a.IsSteps).ToList();

    /// <summary>Reads the counter and adds the steps since the last reading to every active Steps activity.</summary>
    public async Task SyncAsync()
    {
        if (!counter.IsSupported || !counter.HasAccess || !tracker.IsLoaded)
        {
            return;
        }

        var activities = StepActivities();
        if (activities.Count == 0)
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
            foreach (var a in activities)
            {
                await tracker.AddStepsAsync(a.Id, steps);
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
