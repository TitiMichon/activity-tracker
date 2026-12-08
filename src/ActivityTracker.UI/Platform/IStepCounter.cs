using ActivityTracker.Core.Services;

namespace ActivityTracker.UI.Platform;

/// <summary>
/// The phone's step counter (#193), for the Steps tracker. Only the Android app has one, on phones with the sensor;
/// Android asks the user first ("Physical activity").
/// </summary>
public interface IStepCounter
{
    /// <summary>The phone has a step counter: the Steps template is offered.</summary>
    bool IsSupported { get; }

    /// <summary>The user let the app read it.</summary>
    bool HasAccess { get; }

    /// <summary>Asks the user to let the app read it; true once allowed.</summary>
    Task<bool> RequestAccessAsync();

    /// <summary>The counter now, or null when it can't be read.</summary>
    Task<StepReading?> ReadAsync();
}

public sealed class NoStepCounter : IStepCounter
{
    public bool IsSupported => false;

    public bool HasAccess => false;

    public Task<bool> RequestAccessAsync() => Task.FromResult(false);

    public Task<StepReading?> ReadAsync() => Task.FromResult<StepReading?>(null);
}
