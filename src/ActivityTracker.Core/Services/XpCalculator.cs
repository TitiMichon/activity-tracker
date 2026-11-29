using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// How much XP each thing is worth (#46). Self-motivation, trust-based: nothing is checked against cheating.
/// Change the defaults here to tune the game; XP is recomputed from the history, so a change applies to the past too.
/// </summary>
public sealed record XpRules
{
    public static XpRules Default { get; } = new();

    /// <summary>A task ticked, on the day it was ticked.</summary>
    public double Task { get; init; } = 10;

    /// <summary>
    /// Shared between the subtasks of a task (a fraction each: 10 / 4 = 2.5 XP for one of 4 steps), on the day each one
    /// was ticked. On top of <see cref="Task"/>: a task split into steps is worth up to twice a simple one.
    /// </summary>
    public double Subtasks { get; init; } = 10;

    /// <summary>
    /// An entry of an activity, for each of the first <see cref="Schedule.TimesPerDay"/> entries of that activity in a
    /// day (8 glasses of water for an 8×-a-day activity).
    /// </summary>
    public double Entry { get; init; } = 5;

    /// <summary>Each entry of an activity beyond its times per day (diminishing returns).</summary>
    public double ExtraEntry { get; init; } = 1;

    /// <summary>
    /// A finished day within an "at most" goal (a limit), even with nothing logged. Entries of a limited activity
    /// earn nothing, and never cost anything: logging a cigarette is not a penalty, only going over the limit forgoes
    /// this XP.
    /// </summary>
    public double LimitDay { get; init; } = 5;

    /// <summary>Per day of a streak beyond its first (day 2: +2, day 3: +4…), up to <see cref="StreakMax"/>.</summary>
    public double StreakStep { get; init; } = 2;

    /// <summary>Most a streak adds in a day, per activity.</summary>
    public double StreakMax { get; init; } = 10;

    /// <summary>
    /// An objective met, by period: "at least" goals on the day the target is reached, "at most" goals at the end of a
    /// period that stayed within the limit (a "total" limit on its deadline).
    /// </summary>
    public double GoalDay { get; init; } = 5;

    public double GoalWeek { get; init; } = 20;

    public double GoalMonth { get; init; } = 50;

    public double GoalYear { get; init; } = 150;

    public double GoalTotal { get; init; } = 100;

    /// <summary>Most XP counted in one day, everything included.</summary>
    public double DailyCap { get; init; } = 150;

    /// <summary>XP from level 1 to level 2; each level after needs <see cref="LevelStep"/> more than the one before.</summary>
    public int FirstLevel { get; init; } = 100;

    public int LevelStep { get; init; } = 50;

    public double GoalBonus(GoalPeriod period) => period switch
    {
        GoalPeriod.Day => GoalDay,
        GoalPeriod.Week => GoalWeek,
        GoalPeriod.Month => GoalMonth,
        GoalPeriod.Year => GoalYear,
        _ => GoalTotal,
    };

    /// <summary>XP needed to go from <paramref name="level"/> to the next one: 100, 150, 200…</summary>
    public int ToNextLevel(int level) => FirstLevel + LevelStep * (level - 1);
}

/// <summary>Where XP came from, before the daily cap.</summary>
public sealed record XpBreakdown(double Tasks, double Subtasks, double Entries, double Limits, double Streaks, double Goals)
{
    public static XpBreakdown Zero { get; } = new(0, 0, 0, 0, 0, 0);

    public double Raw => Tasks + Subtasks + Entries + Limits + Streaks + Goals;

    public XpBreakdown Plus(XpBreakdown other) => new(
        Tasks + other.Tasks, Subtasks + other.Subtasks, Entries + other.Entries,
        Limits + other.Limits, Streaks + other.Streaks, Goals + other.Goals);
}

/// <summary>The XP of one day.</summary>
/// <param name="Earned">What counts: <see cref="XpBreakdown.Raw"/> within the daily cap, rounded.</param>
public sealed record XpDay(DateOnly Date, XpBreakdown Sources, int Earned);

/// <summary>A level and the way to the next one.</summary>
/// <param name="Start">Total XP at which this level began.</param>
/// <param name="Next">Total XP at which the next level begins.</param>
public sealed record XpLevel(int Level, int Xp, int Start, int Next)
{
    /// <summary>XP earned since this level began.</summary>
    public int Into => Xp - Start;

    /// <summary>XP from this level to the next.</summary>
    public int Span => Next - Start;

    public int Remaining => Next - Xp;

    public double Ratio => Span <= 0 ? 0 : (double)Into / Span;

    public static XpLevel For(int xp, XpRules? rules = null)
    {
        rules ??= XpRules.Default;
        int level = 1, start = 0;
        while (xp >= start + rules.ToNextLevel(level))
        {
            start += rules.ToNextLevel(level);
            level++;
        }

        return new XpLevel(level, xp, start, start + rules.ToNextLevel(level));
    }
}

/// <summary>The XP earned up to a day, with its sources and per day.</summary>
/// <param name="Total">Everything earned (what coins can be taken from: coins = earned − spent, #47).</param>
/// <param name="Sources">All the sources added up, before the daily cap.</param>
/// <param name="OverCap">XP left out by the daily cap.</param>
/// <param name="Today">XP earned today so far.</param>
/// <param name="Days">The days with XP, in order.</param>
public sealed record XpSummary(int Total, XpLevel Level, XpBreakdown Sources, int OverCap, int Today, IReadOnlyList<XpDay> Days);

/// <summary>
/// Computes XP from the history (entries, tasks with their DoneAt, goals and streaks) instead of keeping a running
/// total, so undo, delete, import and restore points always agree with it. The current rules and settings of each
/// activity apply to its whole history: changing a goal changes the XP it earned. A deleted activity takes the XP of its
/// entries with it; an archived one keeps it. Nothing after <c>today</c> counts. Linear in the data (a few years of
/// entries take milliseconds).
/// </summary>
public static class XpCalculator
{
    public static XpSummary Compute(TrackerData data, DateOnly today, XpRules? rules = null) =>
        Compute(data.Activities, data.Entries, data.Tasks, today, data.Settings.FirstDayOfWeek, rules);

    public static XpSummary Compute(
        IEnumerable<Activity> activities, IEnumerable<Entry> entries, IEnumerable<TaskItem> tasks,
        DateOnly today, DayOfWeek firstDay, XpRules? rules = null)
    {
        rules ??= XpRules.Default;
        var days = new Dictionary<DateOnly, double[]>();
        void Add(DateOnly date, Source source, double xp)
        {
            if (xp == 0 || date > today)
            {
                return;
            }

            if (!days.TryGetValue(date, out var sums))
            {
                days[date] = sums = new double[6];
            }

            sums[(int)source] += xp;
        }

        AddTasks(tasks, rules, Add);

        var byActivity = entries.Where(e => e.Date <= today).ToLookup(e => e.ActivityId);
        foreach (var activity in activities)
        {
            var own = byActivity[activity.Id].ToList();
            if (activity.Goal is { IsLimit: true })
            {
                AddLimit(activity, own, today, firstDay, rules, Add);
            }
            else
            {
                AddEntries(activity, own, rules, Add);
                AddStreaks(activity, own, today, rules, Add);
                AddGoals(activity, own, today, firstDay, rules, Add);
            }
        }

        var perDay = days.OrderBy(kv => kv.Key)
            .Select(kv =>
            {
                var s = kv.Value;
                var sources = new XpBreakdown(s[0], s[1], s[2], s[3], s[4], s[5]);
                return new XpDay(kv.Key, sources, (int)Math.Round(Math.Min(sources.Raw, rules.DailyCap)));
            })
            .ToList();

        var total = perDay.Sum(d => d.Earned);
        var all = perDay.Aggregate(XpBreakdown.Zero, (sum, d) => sum.Plus(d.Sources));
        return new XpSummary(
            total,
            XpLevel.For(total, rules),
            all,
            Math.Max(0, (int)Math.Round(all.Raw) - total),
            perDay.LastOrDefault(d => d.Date == today)?.Earned ?? 0,
            perDay);
    }

    private enum Source
    {
        Tasks,
        Subtasks,
        Entries,
        Limits,
        Streaks,
        Goals,
    }

    private static void AddTasks(IEnumerable<TaskItem> tasks, XpRules rules, Action<DateOnly, Source, double> add)
    {
        foreach (var task in tasks)
        {
            if (task.DoneAt is { } doneAt)
            {
                add(DateOnly.FromDateTime(doneAt), Source.Tasks, rules.Task);
            }

            var share = task.Subtasks.Count == 0 ? 0 : rules.Subtasks / task.Subtasks.Count;
            foreach (var subtask in task.Subtasks.Where(s => s.Done))
            {
                // Ticked before subtasks kept their time: on the day the task was ticked, if it was.
                if ((subtask.DoneAt ?? task.DoneAt) is { } at)
                {
                    add(DateOnly.FromDateTime(at), Source.Subtasks, share);
                }
            }
        }
    }

    private static void AddEntries(Activity activity, List<Entry> entries, XpRules rules, Action<DateOnly, Source, double> add)
    {
        var full = DayProgress.RequiredFor(activity);
        foreach (var day in entries.GroupBy(e => e.Date))
        {
            var count = day.Count();
            add(day.Key, Source.Entries, Math.Min(count, full) * rules.Entry + Math.Max(0, count - full) * rules.ExtraEntry);
        }
    }

    /// <summary>
    /// The days that extend a streak, as in <see cref="StreakCalculator"/>: planned days done (every day for an
    /// activity without a schedule); days that are not planned neither extend nor break it, and today does not break it.
    /// </summary>
    private static void AddStreaks(Activity activity, List<Entry> entries, DateOnly today, XpRules rules, Action<DateOnly, Source, double> add)
    {
        var required = DayProgress.RequiredFor(activity);
        var done = entries.GroupBy(e => e.Date).Where(g => g.Count() >= required).Select(g => g.Key).ToHashSet();
        if (done.Count == 0)
        {
            return;
        }

        var first = done.Min() < activity.StartDate ? done.Min() : activity.StartDate;
        var run = 0;
        for (var day = first; day <= today; day = day.AddDays(1))
        {
            if (activity.Schedule.Frequency != Frequency.None && !ScheduleCalculator.IsPlanned(activity, day))
            {
                continue;
            }

            if (done.Contains(day))
            {
                run++;
                add(day, Source.Streaks, StreakBonus(run, rules));
            }
            else if (day != today)
            {
                run = 0;
            }
        }
    }

    private static double StreakBonus(int run, XpRules rules) => Math.Min(rules.StreakStep * (run - 1), rules.StreakMax);

    /// <summary>"At least" goals: a bonus on the day each period reaches its target.</summary>
    private static void AddGoals(Activity activity, List<Entry> entries, DateOnly today, DayOfWeek firstDay, XpRules rules, Action<DateOnly, Source, double> add)
    {
        if (activity.Goal is not { Target: > 0 } goal)
        {
            return;
        }

        var bonus = rules.GoalBonus(goal.Period);
        DateOnly? periodStart = null;
        double soFar = 0;
        foreach (var day in entries.GroupBy(e => e.Date).OrderBy(g => g.Key))
        {
            if (goal.Period == GoalPeriod.Total && (day.Key < activity.StartDate || day.Key > (activity.Deadline ?? today)))
            {
                continue;
            }

            var (start, _) = GoalCalculator.PeriodRange(activity, goal.Period, day.Key, firstDay);
            if (start != periodStart)
            {
                periodStart = start;
                soFar = 0;
            }

            var before = soFar;
            soFar += GoalCalculator.Measure(activity, goal.Metric, day);
            if (before < goal.Target && soFar >= goal.Target)
            {
                add(day.Key, Source.Goals, bonus);
            }
        }
    }

    /// <summary>
    /// "At most" goals: each finished day within the limit (today is not over yet), its streak, and a bonus for each
    /// period that ended within the limit. What was logged earns nothing and costs nothing. An archived activity only
    /// counts up to its last entry.
    /// </summary>
    private static void AddLimit(Activity activity, List<Entry> entries, DateOnly today, DayOfWeek firstDay, XpRules rules, Action<DateOnly, Source, double> add)
    {
        var goal = activity.Goal!;
        var bonus = rules.GoalBonus(goal.Period);
        var last = today.AddDays(-1);
        if (activity.Archived)
        {
            // No longer followed: the days without anything logged after it was given up don't count.
            if (entries.Count == 0)
            {
                return;
            }

            var lastEntry = entries.Max(e => e.Date);
            last = lastEntry < last ? lastEntry : last;
        }

        var run = 0;
        foreach (var day in GoalCalculator.LimitDays(activity, entries, activity.StartDate, last, firstDay))
        {
            if (!day.Within)
            {
                run = 0;
                continue;
            }

            run++;
            add(day.Date, Source.Limits, rules.LimitDay);
            add(day.Date, Source.Streaks, StreakBonus(run, rules));

            var closes = goal.Period == GoalPeriod.Total
                ? day.Date == activity.Deadline
                : day.Date == activity.Deadline || day.Date == GoalCalculator.PeriodRange(activity, goal.Period, day.Date, firstDay).End;
            if (closes)
            {
                add(day.Date, Source.Goals, bonus);
            }
        }
    }
}
