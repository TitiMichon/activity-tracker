using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Gamification;

/// <summary>What earned XP or gold (#46, #47).</summary>
public enum RewardSource
{
    /// <summary>A to-do item checked.</summary>
    Todo,

    /// <summary>A tracker logged that day.</summary>
    Tracker,

    /// <summary>A day with something logged or checked.</summary>
    ActiveDay,

    /// <summary>A planned activity done on its day.</summary>
    Activity,

    /// <summary>A tracker logged 3, 5 or 7 days in a row in a week.</summary>
    TrackerStreak,

    /// <summary>An activity's weekly objective met.</summary>
    WeeklyObjective,
}

/// <summary>One reward, on the day it was earned.</summary>
public sealed record Reward(DateOnly Date, RewardSource Source, int Xp, int Gold, Guid? ActivityId = null);

/// <summary>Where the player is: their level, the XP in it, and their gold.</summary>
public sealed record PlayerProgress(int TotalXp, int Level, int LevelXp, int LevelNeeded, int GoldEarned, int GoldSpent)
{
    public int Gold => GoldEarned - GoldSpent;
}

/// <summary>
/// The XP and gold of the gamification (#209, rules in the epic), always computed from the history, never stored: an
/// undone entry takes its reward back, and a backup or a synced device gives the same numbers. Nothing is lost when a
/// rule changes: the rewards are worked out again. Only what is up to <c>today</c> counts.
/// </summary>
public static class Rewards
{
    public const int TodoXp = 1, TodoXpPerDay = 10;
    public const int TrackerXp = 1, TrackersPerDay = 5;
    public const int ActiveDayXp = 2;
    public const int ActivityXp = 50, ActivityXpPerDay = 100;
    public const int ActivityGold = 5, ActivitiesWithGoldPerDay = 3;
    public const int WeeklyObjectiveGold = 25, WeeklyObjectivesPerWeek = 2;
    public const int StreakRewardsPerWeek = 2;

    /// <summary>XP needed to go from <paramref name="level"/> to the next one: 100, 200, 300…</summary>
    public static int Needed(int level) => 100 * level;

    /// <summary>The reward of a streak of <paramref name="days"/> days in a row in a week (XP and gold alike): 3, 7 or 10.</summary>
    public static int StreakReward(int days) => days >= 7 ? 10 : days >= 5 ? 7 : days >= 3 ? 3 : 0;

    public static PlayerProgress Progress(TrackerData data, DateOnly today, int goldSpent = 0) =>
        Progress(Compute(data, today), goldSpent);

    /// <summary>The progress from rewards already worked out.</summary>
    public static PlayerProgress Progress(IReadOnlyList<Reward> rewards, int goldSpent = 0)
    {
        var total = rewards.Sum(r => r.Xp);
        var (level, into) = LevelOf(total);
        return new PlayerProgress(total, level, into, Needed(level), rewards.Sum(r => r.Gold), goldSpent);
    }

    /// <summary>The level reached with <paramref name="xp"/>, from 1, and the XP already in it.</summary>
    public static (int Level, int Into) LevelOf(int xp)
    {
        var level = 1;
        while (xp >= Needed(level))
        {
            xp -= Needed(level);
            level++;
        }

        return (level, xp);
    }

    /// <summary>Every reward up to <paramref name="today"/>, day by day.</summary>
    public static IReadOnlyList<Reward> Compute(TrackerData data, DateOnly today)
    {
        var rewards = new List<Reward>();
        var firstDay = data.Settings.FirstDayOfWeek;
        var entriesByDay = data.Entries.Where(e => e.Date <= today).ToLookup(e => e.Date);
        var doneByDay = data.Tasks.Where(t => t.DoneAt is { } at && DateOnly.FromDateTime(at) <= today)
            .ToLookup(t => DateOnly.FromDateTime(t.DoneAt!.Value));
        var trackers = data.Activities.Where(a => a.IsTracker).Select(a => a.Id).ToHashSet();
        var activities = data.Activities.Where(a => !a.IsTracker).ToList();

        var days = entriesByDay.Select(g => g.Key).Concat(doneByDay.Select(g => g.Key));
        var limitStarts = activities.Where(a => a.Goal is { IsLimit: true }).Select(a => a.StartDate);
        var from = days.Concat(limitStarts).DefaultIfEmpty(today).Min();
        if (from > today)
        {
            return rewards;
        }

        // Limit activities ("at most 5 a day"): a day within the limit counts as done (#209).
        var withinLimit = activities.Where(a => a.Goal is { IsLimit: true })
            .ToDictionary(a => a.Id, a => GoalCalculator.LimitDays(a, data.Entries, from, today, firstDay)
                .Where(d => d.Within).Select(d => d.Date).ToHashSet());

        for (var day = from; day <= today; day = day.AddDays(1))
        {
            var entries = entriesByDay[day].ToList();
            var todos = doneByDay[day].Count();

            if (todos > 0)
            {
                rewards.Add(new Reward(day, RewardSource.Todo, Math.Min(todos, TodoXpPerDay) * TodoXp, 0));
            }

            var trackersLogged = entries.Where(e => trackers.Contains(e.ActivityId)).Select(e => e.ActivityId).Distinct().Count();
            if (trackersLogged > 0)
            {
                rewards.Add(new Reward(day, RewardSource.Tracker, Math.Min(trackersLogged, TrackersPerDay) * TrackerXp, 0));
            }

            if (entries.Count > 0 || todos > 0)
            {
                rewards.Add(new Reward(day, RewardSource.ActiveDay, ActiveDayXp, 0));
            }

            var xpLeft = ActivityXpPerDay;
            var goldLeft = ActivitiesWithGoldPerDay;
            foreach (var activity in activities)
            {
                if (!ScheduleCalculator.IsDue(activity, day) || !IsDone(activity, day, entries, withinLimit))
                {
                    continue;
                }

                var xp = Math.Min(ActivityXp, xpLeft);
                var gold = goldLeft > 0 ? ActivityGold : 0;
                xpLeft -= xp;
                goldLeft -= gold > 0 ? 1 : 0;
                if (xp > 0 || gold > 0)
                {
                    rewards.Add(new Reward(day, RewardSource.Activity, xp, gold, activity.Id));
                }
            }

            // Once a week is over (or on today), its streaks and objectives.
            var weekStart = CalendarMath.StartOfWeek(day, firstDay);
            if (day == weekStart.AddDays(6) || day == today)
            {
                rewards.AddRange(Week(data, weekStart, today, trackers, activities, withinLimit));
            }
        }

        return rewards;
    }

    /// <param name="entries">The day's entries.</param>
    private static bool IsDone(Activity activity, DateOnly day, IEnumerable<Entry> entries, Dictionary<Guid, HashSet<DateOnly>> withinLimit) =>
        activity.Goal is { IsLimit: true }
            ? withinLimit[activity.Id].Contains(day)
            : DayProgress.Of(activity, entries, day).IsDone;

    private static IEnumerable<Reward> Week(TrackerData data, DateOnly start, DateOnly today, HashSet<Guid> trackers,
        List<Activity> activities, Dictionary<Guid, HashSet<DateOnly>> withinLimit)
    {
        var end = start.AddDays(6) < today ? start.AddDays(6) : today;
        var inWeek = data.Entries.Where(e => e.Date >= start && e.Date <= end).ToList();

        // Tracker streaks: the longest run of days in a row in the week; the 2 best trackers are rewarded.
        var streaks = inWeek.Where(e => trackers.Contains(e.ActivityId))
            .GroupBy(e => e.ActivityId)
            .Select(g => (Id: g.Key, Reward: StreakReward(LongestRun(g.Select(e => e.Date).ToHashSet(), start, end))))
            .Where(s => s.Reward > 0)
            .OrderByDescending(s => s.Reward)
            .Take(StreakRewardsPerWeek);
        foreach (var (id, reward) in streaks)
        {
            yield return new Reward(end, RewardSource.TrackerStreak, reward, reward, id);
        }

        // Weekly objectives met: "3 times a week" once reached; "at most 5 a week" once the week stayed under.
        var weekOver = start.AddDays(6) <= today;
        var met = activities.Where(a => a.Goal is { Period: GoalPeriod.Week } goal && a.StartDate <= end
                && (goal.IsLimit ? weekOver && withinLimit[a.Id].Contains(start.AddDays(6)) : GoalCalculator.Progress(a, inWeek, end, data.Settings.FirstDayOfWeek)!.IsMet))
            .Take(WeeklyObjectivesPerWeek);
        foreach (var activity in met)
        {
            yield return new Reward(end, RewardSource.WeeklyObjective, 0, WeeklyObjectiveGold, activity.Id);
        }
    }

    private static int LongestRun(HashSet<DateOnly> days, DateOnly start, DateOnly end)
    {
        int best = 0, run = 0;
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            run = days.Contains(day) ? run + 1 : 0;
            best = Math.Max(best, run);
        }

        return best;
    }
}
