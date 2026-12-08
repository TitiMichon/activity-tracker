namespace ActivityTracker.Core.Services;

/// <summary>
/// A reading of the phone's step counter (#193): the steps it counted since the phone started, and when it started.
/// </summary>
public sealed record StepReading(double Counter, DateTimeOffset BootedAt);

/// <summary>
/// The steps between two readings of the phone's step counter (#193). The counter only goes up while the phone is on and
/// starts again from 0 when it restarts, so the app keeps its last reading and adds what was walked since.
/// </summary>
public static class StepCounting
{
    /// <summary>How far apart two start times can be for the same start (they are worked out from the clock).</summary>
    public static readonly TimeSpan SameBoot = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The steps walked since <paramref name="previous"/>: none for the first reading (counting starts then), all the
    /// counter's steps after a restart, else the difference.
    /// </summary>
    public static double Since(StepReading? previous, StepReading now)
    {
        if (previous is null)
        {
            return 0;
        }

        var restarted = (now.BootedAt - previous.BootedAt).Duration() > SameBoot || now.Counter < previous.Counter;
        return Math.Max(0, restarted ? now.Counter : now.Counter - previous.Counter);
    }
}
