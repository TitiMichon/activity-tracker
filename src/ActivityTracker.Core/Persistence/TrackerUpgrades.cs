using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Persistence;

/// <summary>
/// One-time changes to the content of saved data (not its shape, see <see cref="TrackerMigrations"/>).
/// Each runs once: its key is then kept in <see cref="TrackerData.Upgrades"/>, so later edits by the user stay.
/// </summary>
public static class TrackerUpgrades
{
    public const string MoodTracker = "mood-tracker";

    public const string TrackerDailyAmounts = "tracker-daily-amounts";

    public const string TodayIconAndName = "today-icon-and-name";

    private static readonly (string Key, Action<TrackerData> Apply)[] All =
    [
        (MoodTracker, MoodTemplateToTracker),
        (TrackerDailyAmounts, DailyObjectiveToGoalOrLimit),
        (TodayIconAndName, IconAndNameOnToday),
    ];

    public static IReadOnlyList<string> Keys { get; } = All.Select(u => u.Key).ToList();

    /// <summary>Applies the upgrades <paramref name="data"/> has not had yet.</summary>
    public static void Apply(TrackerData data)
    {
        foreach (var (key, apply) in All)
        {
            if (!data.Upgrades.Contains(key))
            {
                apply(data);
                data.Upgrades.Add(key);
            }
        }
    }

    /// <summary>Levels of the Mood template before v1.3: emoji, red to green.</summary>
    private static readonly Dictionary<string, (string Icon, string Color)> OldMoodLevels = new()
    {
        ["awful"] = ("😫", "#dc2626"),
        ["bad"] = ("😕", "#f97316"),
        ["ok"] = ("😐", "#eab308"),
        ["good"] = ("🙂", "#84cc16"),
        ["great"] = ("😄", "#16a34a"),
    };

    /// <summary>
    /// A Mood made from the template becomes a tracker with the calm levels (blue to yellow, no emoji).
    /// Its entries are untouched (history and colors set on single entries are kept), and so is a level the user
    /// changed: only the template's own icon and color are replaced.
    /// </summary>
    private static void MoodTemplateToTracker(TrackerData data)
    {
        foreach (var activity in data.Activities.Where(IsFromMoodTemplate))
        {
            activity.IsTracker = true;
            foreach (var option in activity.Options)
            {
                var old = OldMoodLevels[option.Id];
                if (option.Icon == old.Icon)
                {
                    option.Icon = "";
                }

                if (string.Equals(option.Color, old.Color, StringComparison.OrdinalIgnoreCase))
                {
                    option.Color = ActivityTemplates.MoodLevels.First(l => l.Id == option.Id).Color;
                }
            }
        }
    }

    /// <summary>
    /// A Quantity tracker's objective per day on its total ("8 glasses a day", "at most 3 coffees a day") becomes its
    /// daily goal or limit (#96), which the tracker editor shows next to the unit. Other objectives stay.
    /// </summary>
    private static void DailyObjectiveToGoalOrLimit(TrackerData data)
    {
        foreach (var tracker in data.Activities.Where(a => a.IsTracker && a.Kind == ActivityKind.Quantity))
        {
            if (tracker.Goal is not { Period: GoalPeriod.Day, Metric: GoalMetric.Sum } goal)
            {
                continue;
            }

            if (goal.IsLimit)
            {
                tracker.DailyLimit ??= goal.Target;
            }
            else
            {
                tracker.DailyGoal ??= goal.Target;
            }

            tracker.Goal = null;
        }
    }

    /// <summary>
    /// Today shows a tracker's icon and name under its circle (#109). "Icon on Today" used to be on by default, and
    /// meant the icon instead of the name: it is turned off on every tracker, so they all show both.
    /// </summary>
    private static void IconAndNameOnToday(TrackerData data)
    {
        foreach (var activity in data.Activities)
        {
            activity.ShowIconOnToday = false;
        }
    }

    private static bool IsFromMoodTemplate(Activity activity) =>
        activity.Kind == ActivityKind.Scale
        && activity.Options.Count == OldMoodLevels.Count
        && activity.Options.All(o => o.Id is not null && OldMoodLevels.ContainsKey(o.Id))
        && activity.Options.Select(o => o.Id).Distinct().Count() == OldMoodLevels.Count;
}
