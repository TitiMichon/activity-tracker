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

    /// <summary>Every to-do of an event done by its day (#248).</summary>
    EventReady,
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
    public const int ActivityGold = 5;

    /// <summary>
    /// From this day (#269), an activity with a weekly objective gives no more gold once the objective is met that week:
    /// a coin a session until then. Before it, the gold earned stays as it was.
    /// </summary>
    public static readonly DateOnly SessionGoldUntilObjectiveSince = new(2026, 12, 10);
    public const int WeeklyObjectiveGold = 25, WeeklyObjectiveXp = 20;

    /// <summary>
    /// The Steps activity's own gold (#288), from <see cref="StepsGoldSince"/>: its daily target reached (6,000 steps by
    /// default) gives 2, its stretch (10,000) 5 more; it no longer gives the gold of a day logged (it logs itself).
    /// </summary>
    public const int StepsTargetGold = 2, StepsStretchGold = 5;

    public static readonly DateOnly StepsGoldSince = new(2026, 12, 10);

    /// <summary>An event's to-dos all done by its day (#248): XP only since #265, no gold.</summary>
    public const int EventReadyGold = 0, EventReadyXp = 5;

    /// <summary>An event's to-do counts this many to-dos in the day's to-do XP (#265).</summary>
    public const int EventTodoWeight = 2;

    /// <summary>XP needed to go from <paramref name="level"/> to the next one: 100, 200, 300…</summary>
    public static int Needed(int level) => 100 * level;

    /// <summary>The XP of a streak of <paramref name="days"/> days in a row in a week: 3, 7 or 10.</summary>
    public static int StreakReward(int days) => days >= 7 ? 10 : days >= 5 ? 7 : days >= 3 ? 3 : 0;

    /// <summary>The gold of a streak of <paramref name="days"/> days in a row in a week: 1, 2 or 3 (#240), less than an activity.</summary>
    public static int StreakGold(int days) => days >= 7 ? 3 : days >= 5 ? 2 : days >= 3 ? 1 : 0;

    public static PlayerProgress Progress(TrackerData data, DateOnly today, int goldSpent = 0) =>
        Progress(Compute(data, today), goldSpent);

    /// <summary>The progress from rewards already worked out.</summary>
    public static PlayerProgress Progress(IReadOnlyList<Reward> rewards, int goldSpent = 0, int bonusXp = 0)
    {
        var total = rewards.Sum(r => r.Xp) + bonusXp;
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
        var logs = data.Entries.ToLookup(e => e.ActivityId); // for the plans that follow what was done (#334)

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
            var todos = doneByDay[day].Sum(t => t.EventId is null ? 1 : EventTodoWeight); // an event's to-do counts double (#265)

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

            // An activity's gold comes with its first log of the day (#249), or with a planned day done (a limit kept);
            // its XP with a planned day done.
            var xpLeft = ActivityXpPerDay;
            foreach (var activity in activities)
            {
                var done = ScheduleCalculator.IsDue(activity, day, logs[activity.Id]) && IsDone(activity, day, entries, withinLimit);
                var logged = activity.Goal is not { IsLimit: true } && entries.Any(e => e.ActivityId == activity.Id);
                if (!done && !logged)
                {
                    continue;
                }

                var xp = done ? Math.Min(ActivityXp, xpLeft) : 0;
                xpLeft -= xp;
                var gold = HasStepsGold(activity, day) ? StepsGold(activity, entries, day)
                    : ObjectiveMetBefore(data, activity, day) ? 0 : ActivityGold;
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

        rewards.AddRange(EventsReady(data, today));
        return rewards;
    }

    /// <summary>
    /// The events whose to-dos were all done by their day (#248), on the day the last one was done. An event with to-dos
    /// not come yet (more days before) waits for them.
    /// </summary>
    private static IEnumerable<Reward> EventsReady(TrackerData data, DateOnly today)
    {
        var todos = data.Events.ToDictionary(e => e.Id, e => e.Todos.Count);
        return data.Tasks.Where(t => t is { EventId: not null, EventDate: not null })
            .GroupBy(t => (Event: t.EventId!.Value, Day: t.EventDate!.Value))
            .Where(g => todos.TryGetValue(g.Key.Event, out var count) && count > 0 && g.Count() >= count
                && g.All(t => t.DoneAt is { } at && DateOnly.FromDateTime(at) <= g.Key.Day))
            .Select(g => (Last: g.Max(t => DateOnly.FromDateTime(t.DoneAt!.Value)), g.Key.Event))
            .Where(r => r.Last <= today)
            .Select(r => new Reward(r.Last, RewardSource.EventReady, EventReadyXp, EventReadyGold, r.Event));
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

        // Tracker streaks: the longest run of days in a row in the week, for every tracker (#240).
        var streaks = inWeek.Where(e => trackers.Contains(e.ActivityId))
            .GroupBy(e => e.ActivityId)
            .Select(g => (Id: g.Key, Run: LongestRun(g.Select(e => e.Date).ToHashSet(), start, end)))
            .Select(s => (s.Id, Reward: StreakReward(s.Run), Gold: StreakGold(s.Run)))
            .Where(s => s.Reward > 0)
            .OrderByDescending(s => s.Reward);
        foreach (var (id, reward, gold) in streaks)
        {
            yield return new Reward(end, RewardSource.TrackerStreak, reward, gold, id);
        }

        // Weekly objectives met and collected (#249).
        var claimed = data.Claims.Select(c => c.Id).ToHashSet();
        foreach (var activity in ObjectivesMet(data, start, today, activities, withinLimit).Where(a => claimed.Contains(ClaimId(a.Id, start))))
        {
            yield return new Reward(end, RewardSource.WeeklyObjective, WeeklyObjectiveXp, WeeklyObjectiveGold, activity.Id);
        }
    }

    /// <summary>Weekly objectives met in the week from <paramref name="start"/>: "3 times a week" once reached; "at most 5 a week" once the week stayed under.</summary>
    private static IEnumerable<Activity> ObjectivesMet(TrackerData data, DateOnly start, DateOnly today, List<Activity> activities,
        Dictionary<Guid, HashSet<DateOnly>> withinLimit)
    {
        var end = start.AddDays(6) < today ? start.AddDays(6) : today;
        var inWeek = data.Entries.Where(e => e.Date >= start && e.Date <= end).ToList();
        var weekOver = start.AddDays(6) <= today;
        return activities.Where(a => a.Goal is { Period: GoalPeriod.Week } goal && a.StartDate <= end
            && (goal.IsLimit
                ? weekOver && withinLimit.TryGetValue(a.Id, out var within) && within.Contains(start.AddDays(6))
                : GoalCalculator.Progress(a, inWeek, end, data.Settings.FirstDayOfWeek)!.IsMet));
    }

    /// <summary>
    /// Whether the activity's weekly objective ("3 times a week", "150 min a week") was met earlier in the week of
    /// <paramref name="day"/> (#269): its sessions give no more gold then. Never before <see cref="SessionGoldUntilObjectiveSince"/>.
    /// </summary>
    public static bool ObjectiveMetBefore(TrackerData data, Activity activity, DateOnly day)
    {
        if (day < SessionGoldUntilObjectiveSince || activity.Goal is not { Period: GoalPeriod.Week, IsLimit: false })
        {
            return false;
        }

        var firstDay = data.Settings.FirstDayOfWeek;
        var start = CalendarMath.StartOfWeek(day, firstDay);
        if (day == start)
        {
            return false;
        }

        var before = data.Entries.Where(e => e.ActivityId == activity.Id && e.Date >= start && e.Date < day).ToList();
        return GoalCalculator.Progress(activity, before, day.AddDays(-1), firstDay)?.IsMet == true;
    }

    /// <summary>True when <paramref name="activity"/> earns the Steps gold (#288) on <paramref name="day"/>.</summary>
    public static bool HasStepsGold(Activity activity, DateOnly day) =>
        activity is { IsSteps: true, Goal: { Period: GoalPeriod.Day, IsLimit: false } } && day >= StepsGoldSince;

    /// <summary>The Steps gold (#288) the day's steps give: 2 at the target, 7 at the stretch.</summary>
    /// <param name="entries">Entries of that day or more; only the activity's on that day count.</param>
    public static int StepsGold(Activity activity, IEnumerable<Entry> entries, DateOnly day)
    {
        if (activity.Goal is not { } goal)
        {
            return 0;
        }

        var steps = entries.Where(e => e.ActivityId == activity.Id && e.Date == day).Sum(e => e.Value ?? 0);
        return (steps >= goal.Target ? StepsTargetGold : 0) + (goal.Stretch is { } stretch && steps >= stretch ? StepsStretchGold : 0);
    }

    /// <summary>The most Steps gold (#288) a day can give.</summary>
    public static int StepsGoldMax(Activity activity) => StepsTargetGold + (activity.Goal?.Stretch is not null ? StepsStretchGold : 0);

    /// <summary>The claim of an activity's objective for the week from <paramref name="weekStart"/> (#249).</summary>
    public static string ClaimId(Guid activityId, DateOnly weekStart) =>
        $"objective:{activityId:N}:{weekStart.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>
    /// The weekly objectives met and not collected yet (#249), this week and the last one: their coin waits on their
    /// card for a tap.
    /// </summary>
    public static IReadOnlyList<(Guid ActivityId, DateOnly WeekStart)> ToCollect(TrackerData data, DateOnly today)
    {
        var firstDay = data.Settings.FirstDayOfWeek;
        var thisWeek = CalendarMath.StartOfWeek(today, firstDay);
        var lastWeek = thisWeek.AddDays(-7);
        var activities = data.Activities.Where(a => !a.IsTracker && !a.Archived).ToList();
        var withinLimit = activities.Where(a => a.Goal is { IsLimit: true })
            .ToDictionary(a => a.Id, a => GoalCalculator.LimitDays(a, data.Entries, lastWeek, today, firstDay)
                .Where(d => d.Within).Select(d => d.Date).ToHashSet());
        var claimed = data.Claims.Select(c => c.Id).ToHashSet();
        return new[] { lastWeek, thisWeek }
            .SelectMany(start => ObjectivesMet(data, start, today, activities, withinLimit).Select(a => (a.Id, start)))
            .Where(c => !claimed.Contains(ClaimId(c.Id, c.start)))
            .ToList();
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
