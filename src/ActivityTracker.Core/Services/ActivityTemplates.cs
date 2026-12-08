using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Services;

/// <summary>Ready-made activities to get started quickly.</summary>
public static class ActivityTemplates
{
    /// <summary>
    /// Levels of the Mood tracker, calm colors from blue (bad) to yellow (good) and no emoji: one can be added per level.
    /// </summary>
    public static IReadOnlyList<(string Id, string Label, string Color, double Score)> MoodLevels { get; } =
    [
        ("awful", "Awful", "#3b82f6", 1),
        ("bad", "Bad", "#6f9fe0", 2),
        ("ok", "Okay", "#a8b4c0", 3),
        ("good", "Good", "#e0cd78", 4),
        ("great", "Great", "#facc15", 5),
    ];

    /// <summary>
    /// Every template. Those offered on Activities (all but <see cref="TrackerKeys"/>) are quantities with a step
    /// (<see cref="Activity.DefaultValue"/>), as new activities are since #132.
    /// </summary>
    public static IReadOnlyList<(string Key, Func<DateOnly, Activity> Create)> All { get; } =
    [
        ("music", start => new Activity
        {
            Name = "Music practice", Icon = "🎸", Color = "#8b5cf6", Kind = ActivityKind.Quantity, Unit = "min", DefaultValue = 30,
            StartDate = start, Schedule = new Schedule { Frequency = Frequency.Daily },
            Goal = new Goal { Period = GoalPeriod.Week, Metric = GoalMetric.Sum, Target = 150 },
        }),
        ("sport", start => new Activity
        {
            // A quantity like every new activity (#132): + adds a session of 30 min; the objective still counts sessions.
            Name = "Sport", Icon = "🏃", Color = "#ef4444", Kind = ActivityKind.Quantity, Unit = "min", DefaultValue = 30, StartDate = start,
            Schedule = new Schedule { Frequency = Frequency.Weekly, DaysOfWeek = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday] },
            Goal = new Goal { Period = GoalPeriod.Week, Metric = GoalMetric.Count, Target = 3 },
        }),
        ("reading", start => new Activity
        {
            Name = "Reading", Icon = "📚", Color = "#f59e0b", Kind = ActivityKind.Quantity, Unit = "pages", DefaultValue = 20,
            StartDate = start, Goal = new Goal { Period = GoalPeriod.Month, Metric = GoalMetric.Sum, Target = 400 },
        }),
        ("mood", start => new Activity
        {
            Name = "Mood", Icon = "🙂", Color = "#14b8a6", Kind = ActivityKind.Scale, StartDate = start, IsTracker = true,
            Schedule = new Schedule { Frequency = Frequency.Daily },
            Options = MoodScale(),
        }),
        ("meditation", start => new Activity
        {
            Name = "Meditation", Icon = "🧘", Color = "#0ea5e9", Kind = ActivityKind.Quantity, Unit = "min", DefaultValue = 10,
            StartDate = start, Schedule = new Schedule { Frequency = Frequency.Daily },
        }),
        ("water", start => new Activity
        {
            Name = "Water", Icon = "💧", Color = "#3b82f6", Kind = ActivityKind.Quantity,
            StartDate = start, IsTracker = true, DailyGoal = 8, // a glass a tap
        }),
        ("steps", start => new Activity
        {
            // The phone counts them (#193), an activity of every day (#198): at least 6,000 a day, 10,000 at best.
            Name = "Steps", Icon = "👟", Color = "#22c55e", Kind = ActivityKind.Quantity, Unit = "steps", StartDate = start,
            Source = Activity.StepsSource, Schedule = new Schedule { Frequency = Frequency.Daily },
            Goal = StepsGoal(),
        }),
    ];

    /// <summary>Templates offered on the Track page (measured every day) rather than on Activities.</summary>
    public static IReadOnlyList<string> TrackerKeys { get; } = ["mood", "water"];

    /// <summary>The Steps activity's objective (#198): at least 6,000 steps a day, 10,000 at best.</summary>
    public static Goal StepsGoal(double target = 6000) => new()
    {
        Period = GoalPeriod.Day, Metric = GoalMetric.Sum, Target = target, Stretch = target < 10000 ? 10000 : null,
    };

    /// <summary>
    /// Special templates (#193), off until picked and only where the device can feed them: Steps needs a step counter.
    /// </summary>
    public static IReadOnlyList<string> SpecialKeys { get; } = ["steps"];

    /// <summary>The levels of the Mood tracker (blue to yellow): what Reset puts back in the tracker editor.</summary>
    public static List<ActivityOption> MoodScale() =>
        MoodLevels.Select(l => new ActivityOption { Id = l.Id, Label = l.Label, Icon = "", Color = l.Color, Score = l.Score }).ToList();

    /// <summary>
    /// The levels are still those of <see cref="MoodScale"/> (same levels, names, colors and icons): Reset would change nothing,
    /// so it needs no confirmation.
    /// </summary>
    public static bool IsMoodScale(IReadOnlyList<ActivityOption> options)
    {
        var mood = MoodScale();
        return options.Count == mood.Count
            && options.Zip(mood).All(p => p.First.Id == p.Second.Id
                && string.Equals(p.First.Color, p.Second.Color, StringComparison.OrdinalIgnoreCase)
                && (p.First.Icon ?? "") == p.Second.Icon
                && (p.First.Label ?? "") == p.Second.Label);
    }

    public static Activity Create(string key, DateOnly start) =>
        All.First(t => t.Key == key).Create(start);

    /// <summary>The data of a new app: the Mood tracker, every one-time upgrade already applied.</summary>
    public static TrackerData NewAppData(DateOnly today)
    {
        var data = new TrackerData { Activities = [Create("mood", today)] };
        data.Upgrades.AddRange(TrackerUpgrades.Keys);
        return data;
    }
}
