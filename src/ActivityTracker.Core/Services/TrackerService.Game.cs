using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    private (DateOnly Today, IReadOnlyList<Reward> Rewards, PlayerProgress Progress)? _progress;

    /// <summary>The progress last shown, to tell what a change earned (#235).</summary>
    private PlayerProgress? _known;

    /// <summary>
    /// A change earned XP or gold (#235): how much of each. Not raised when something is undone, nor for the first
    /// change after the start.
    /// </summary>
    public event Action<int, int>? Rewarded;

    /// <summary>The level, XP and gold (#209), worked out from the history again after each change.</summary>
    public PlayerProgress Progress() => Game().Progress;

    /// <summary>A tracker's 7 days in a row in the week starting on <paramref name="weekStart"/> (#235).</summary>
    public CoinState TrackerWeekCoin(Activity tracker, DateOnly weekStart) => Coins.TrackerWeek(_data, tracker.Id, weekStart, Today);

    /// <summary>The gold an activity planned today can still give (#235).</summary>
    public CoinState ActivityCoin(Activity activity) => Coins.ActivityToday(_data, activity, Game().Rewards, Today);

    /// <summary>The gold an activity can still give today (#288: the Steps gold has two steps).</summary>
    public int ActivityGoldLeft(Activity activity) => Coins.ActivityGoldLeft(_data, activity, Game().Rewards, Today);

    /// <summary>The gold an activity's weekly objective can still give this week (#235).</summary>
    public CoinState ObjectiveCoin(Activity activity) => Coins.Objective(_data, activity, Game().Rewards, Today);

    private (DateOnly Today, IReadOnlyList<Reward> Rewards, PlayerProgress Progress) Game()
    {
        var today = Today;
        if (_progress is not { } cached || cached.Today != today)
        {
            var rewards = Rewards.Compute(_data, today);
            var progress = Rewards.Progress(rewards, ShopItems.Spent(_data.Shop), _data.Shop?.BonusXp ?? 0); // + the test commands' XP (#280)
            progress = progress with { GoldEarned = progress.GoldEarned + (_data.Shop?.Bonus ?? 0) }; // and gold (#236)
            cached = (today, rewards, progress);
            _progress = cached;
            _known ??= cached.Progress;
        }

        return cached;
    }

    /// <summary>The week an activity's met objective waits to be collected (#249), the oldest first; null for none.</summary>
    public DateOnly? ObjectiveToCollect(Activity activity) =>
        Rewards.ToCollect(_data, Today).Where(c => c.ActivityId == activity.Id).Select(c => (DateOnly?)c.WeekStart).FirstOrDefault();

    /// <summary>Collects an activity's met objective (#249): its gold and XP count from now, and float up.</summary>
    public async Task CollectObjectiveAsync(Guid activityId)
    {
        var claims = Rewards.ToCollect(_data, Today).Where(c => c.ActivityId == activityId).ToList();
        if (claims.Count == 0)
        {
            return;
        }

        _data.Claims.Add(new Claim { Id = Rewards.ClaimId(activityId, claims[0].WeekStart), At = Now });
        await PersistAsync();
    }

    /// <summary>After a change: tells what it earned, if anyone listens.</summary>
    private void TellRewards()
    {
        if (Rewarded is null)
        {
            return;
        }

        var before = _known;
        var after = Game().Progress;
        _known = after;
        if (before is null)
        {
            return;
        }

        var xp = Math.Max(0, after.TotalXp - before.TotalXp);
        var gold = Math.Max(0, after.GoldEarned - before.GoldEarned);
        if (xp > 0 || gold > 0)
        {
            Rewarded(xp, gold);
        }
    }
}
