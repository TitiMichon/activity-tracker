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

    public const string TrackerTapAddsOne = "tracker-tap-adds-one";

    public const string TrackerReminders = "tracker-reminders";

    public const string TodoLists = "todo-lists";

    public const string ColorSlots = "color-slots";

    public const string StepsActivity = "steps-activity";

    private static readonly (string Key, Action<TrackerData> Apply)[] All =
    [
        (MoodTracker, MoodTemplateToTracker),
        (TrackerDailyAmounts, DailyObjectiveToGoalOrLimit),
        (TodayIconAndName, IconAndNameOnToday),
        (TrackerTapAddsOne, TapAddsOne),
        (TrackerReminders, TrackerTimesToSettings),
        (TodoLists, TasksToBacklog),
        (ColorSlots, GiveColorSlots),
        (StepsActivity, StepsTrackerToActivity),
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

    /// <summary>
    /// A Quantity tracker counts taps (#110): it has no unit and no step any more, each tap adds 1. A tracker that added
    /// another step per tap (e.g. 250 ml) is counted in taps from now on: its past entries, its daily goal or limit and
    /// an objective on its total are divided by the step, so every day keeps its place against the goal or the limit
    /// (2000 ml of 2000 becomes 8 of 8). The unit and the step are then cleared. Activities are untouched.
    /// </summary>
    private static void TapAddsOne(TrackerData data)
    {
        foreach (var tracker in data.Activities.Where(a => a.IsTracker && a.Kind == ActivityKind.Quantity))
        {
            if (tracker.DefaultValue is double step and > 0 and not 1)
            {
                foreach (var entry in data.Entries.Where(e => e.ActivityId == tracker.Id && e.Value is not null))
                {
                    entry.Value /= step;
                }

                tracker.DailyGoal /= step;
                tracker.DailyLimit /= step;
                if (tracker.Goal is { Metric: GoalMetric.Sum } goal)
                {
                    goal.Target /= step;
                }
            }

            tracker.DefaultValue = null;
            tracker.Unit = null;
        }
    }

    /// <summary>
    /// Trackers share one reminder in Settings (#103) instead of a time each: when an active tracker had a reminder time,
    /// the shared reminder is turned on at the earliest of those hours. The times are then cleared on every tracker.
    /// </summary>
    private static void TrackerTimesToSettings(TrackerData data)
    {
        var trackers = data.Activities.Where(a => a.IsTracker).ToList();
        var times = trackers.Where(t => !t.Archived && t.ReminderTime is not null).Select(t => t.ReminderTime!.Value).ToList();
        var reminders = data.Settings.TrackerReminders ??= new TrackerReminderSettings();
        if (times.Count > 0 && !reminders.Enabled)
        {
            reminders.Enabled = true;
            reminders.Mode = TrackerReminderMode.AtHour;
            reminders.AtHour = times.Min().Hour;
        }

        foreach (var tracker in trackers)
        {
            tracker.ReminderTime = null;
        }
    }

    private static bool IsFromMoodTemplate(Activity activity) =>
        activity.Kind == ActivityKind.Scale
        && activity.Options.Count == OldMoodLevels.Count
        && activity.Options.All(o => o.Id is not null && OldMoodLevels.ContainsKey(o.Id))
        && activity.Options.Select(o => o.Id).Distinct().Count() == OldMoodLevels.Count;

    /// <summary>
    /// The to-do lists (#129): every task goes to Backlog (its default list), and the planned days go, since Today is
    /// no longer a date. Due dates stay: they bring the task into Today on that day.
    /// </summary>
    private static void TasksToBacklog(TrackerData data)
    {
        foreach (var task in data.Tasks)
        {
            task.ListId = Models.TodoList.BacklogId;
            task.ViewIn = null;
            task.PlannedDay = null;
        }
    }

    /// <summary>
    /// Color presets (#148): activities, trackers and the lists made so far take the six slots in turn (in their order),
    /// so a preset paints them all; "My colors" gives them back their colors.
    /// </summary>
    /// <summary>
    /// The Steps tracker of v1.20 becomes the Steps activity (#198): an activity of every day with its objective, the daily
    /// goal it had as the first target. Its days stay.
    /// </summary>
    private static void StepsTrackerToActivity(TrackerData data)
    {
        foreach (var steps in data.Activities.Where(a => a is { IsSteps: true, IsTracker: true }))
        {
            steps.IsTracker = false;
            steps.Unit = "steps";
            steps.Schedule = new Schedule { Frequency = Frequency.Daily };
            steps.Goal = ActivityTemplates.StepsGoal(steps.DailyGoal is > 0 and var goal ? goal : 6000);
            steps.DailyGoal = null;
            steps.DailyLimit = null;
        }
    }

    private static void GiveColorSlots(TrackerData data)
    {
        var slot = 0;
        foreach (var activity in data.Activities.OrderBy(a => a.SortOrder))
        {
            activity.ColorSlot = slot++ % ColorPresets.Slots;
        }

        foreach (var list in data.Lists.Where(l => !TodoList.IsBuiltIn(l.Id)))
        {
            list.ColorSlot = slot++ % ColorPresets.Slots;
        }
    }
}
