using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    private (DateOnly Today, IReadOnlyList<Reward> Rewards, PlayerProgress Progress)? _progress;

    /// <summary>The progress last shown, to tell what a change earned (#235), and its gold from weekly objectives (#240).</summary>
    private PlayerProgress? _known;

    private int _knownObjectiveGold;

    /// <summary>
    /// A change earned XP or gold (#235): how much of each. Not raised when something is undone, nor for the first
    /// change after the start. The gold of a weekly objective isn't in it: it is collected on the Activities tab (#240).
    /// </summary>
    public event Action<int, int>? Rewarded;

    /// <summary>The level, XP and gold (#209), worked out from the history again after each change.</summary>
    public PlayerProgress Progress() => Game().Progress;

    /// <summary>A tracker's 7 days in a row in the week starting on <paramref name="weekStart"/> (#235).</summary>
    public CoinState TrackerWeekCoin(Activity tracker, DateOnly weekStart) => Coins.TrackerWeek(_data, tracker.Id, weekStart, Today);

    /// <summary>The gold an activity planned today can still give (#235).</summary>
    public CoinState ActivityCoin(Activity activity) => Coins.ActivityToday(_data, activity, Game().Rewards, Today);

    /// <summary>The gold an activity's weekly objective can still give this week (#235).</summary>
    public CoinState ObjectiveCoin(Activity activity) => Coins.Objective(_data, activity, Game().Rewards, Today);

    private (DateOnly Today, IReadOnlyList<Reward> Rewards, PlayerProgress Progress) Game()
    {
        var today = Today;
        if (_progress is not { } cached || cached.Today != today)
        {
            var rewards = Rewards.Compute(_data, today);
            var progress = Rewards.Progress(rewards, ShopItems.Spent(_data.Shop));
            progress = progress with { GoldEarned = progress.GoldEarned + (_data.Shop?.Bonus ?? 0) }; // the test command's gold (#236)
            cached = (today, rewards, progress);
            _progress = cached;
            if (_known is null)
            {
                _known = cached.Progress;
                _knownObjectiveGold = ObjectiveGold(rewards);
            }
        }

        return cached;
    }

    private static int ObjectiveGold(IReadOnlyList<Reward> rewards) =>
        rewards.Where(r => r.Source == RewardSource.WeeklyObjective).Sum(r => r.Gold);

    /// <summary>The weekly objectives met this week (#240), to collect their gold on the Activities tab.</summary>
    public IReadOnlyList<Reward> ObjectivesMetThisWeek()
    {
        var weekStart = CalendarMath.StartOfWeek(Today, FirstDayOfWeek);
        return Game().Rewards.Where(r => r.Source == RewardSource.WeeklyObjective && r.Date >= weekStart).ToList();
    }

    /// <summary>After a change: tells what it earned, if anyone listens.</summary>
    private void TellRewards()
    {
        if (Rewarded is null)
        {
            return;
        }

        var before = _known;
        var beforeObjectives = _knownObjectiveGold;
        var (_, rewards, after) = Game();
        _known = after;
        _knownObjectiveGold = ObjectiveGold(rewards);
        if (before is null)
        {
            return;
        }

        var xp = Math.Max(0, after.TotalXp - before.TotalXp);
        var gold = Math.Max(0, after.GoldEarned - before.GoldEarned - (_knownObjectiveGold - beforeObjectives));
        if (xp > 0 || gold > 0)
        {
            Rewarded(xp, gold);
        }
    }
}
