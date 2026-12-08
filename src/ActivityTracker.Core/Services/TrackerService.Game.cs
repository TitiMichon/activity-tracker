using ActivityTracker.Core.Gamification;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    private (DateOnly Today, PlayerProgress Progress)? _progress;

    /// <summary>The level, XP and gold (#209), worked out from the history again after each change.</summary>
    public PlayerProgress Progress()
    {
        var today = Today;
        if (_progress is not { } cached || cached.Today != today)
        {
            cached = (today, Rewards.Progress(_data, today));
            _progress = cached;
        }

        return cached.Progress;
    }
}
