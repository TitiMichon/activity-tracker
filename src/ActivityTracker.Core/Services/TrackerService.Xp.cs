namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    private XpSummary? _xp;
    private DateOnly _xpDay;

    /// <summary>
    /// XP and level computed from the history (see <see cref="XpCalculator"/>), up to today. Kept until the data changes
    /// or the day turns, so pages can read it on every render.
    /// </summary>
    public XpSummary Xp()
    {
        var today = Today;
        if (_xp is null || _xpDay != today)
        {
            _xp = XpCalculator.Compute(_data, today);
            _xpDay = today;
        }

        return _xp;
    }
}
