using System.Text.Json.Serialization;

namespace ActivityTracker.Core.Models;

/// <summary>How a single entry of an activity is measured.</summary>
public enum ActivityKind
{
    /// <summary>Done / not done (e.g. "Went to the gym").</summary>
    Check,

    /// <summary>A number with a unit (e.g. 30 minutes of guitar, 25 pages).</summary>
    Quantity,

    /// <summary>Pick one of predefined options, each with its own icon/color (e.g. mood).</summary>
    Scale,
}

/// <summary>An activity (category) that can be tracked: music, sport, reading, mood...</summary>
public sealed class Activity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>An emoji (or short text) used as the activity logo. Optional for trackers (empty: no icon).</summary>
    public string Icon { get; set; } = "⭐";

    /// <summary>Hex color, e.g. <c>#4f46e5</c>.</summary>
    public string Color { get; set; } = "#4f46e5";

    /// <summary>
    /// Its place in the color presets (#148), 0 to 5: under a preset it takes that slot's color. Null once its color was
    /// picked by hand, which then stays whatever the preset. An optional field: older apps ignore it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ColorSlot { get; set; }

    /// <summary>
    /// While a preset paints it: the color it had before, brought back by "My colors". Null otherwise.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OwnColor { get; set; }

    public ActivityKind Kind { get; set; } = ActivityKind.Check;

    /// <summary>
    /// Unit for <see cref="ActivityKind.Quantity"/> activities (min, pages, km...). Not used by trackers since #110: they
    /// count taps, and the tracker editor clears it.
    /// </summary>
    public string? Unit { get; set; }

    /// <summary>
    /// Value pre-filled when quick-adding a <see cref="ActivityKind.Quantity"/> entry. Not used by trackers since #110:
    /// each tap adds 1 (older trackers with another step were rescaled, see <c>TrackerUpgrades.TrackerTapAddsOne</c>).
    /// </summary>
    public double? DefaultValue { get; set; }

    /// <summary>Options for <see cref="ActivityKind.Scale"/> activities.</summary>
    public List<ActivityOption> Options { get; set; } = [];

    /// <summary>When the activity is expected to happen (periodicity).</summary>
    public Schedule Schedule { get; set; } = new();

    /// <summary>
    /// Optional objective, e.g. "3 times a week" or "120 minutes a week". Activities only since #110: the tracker editor
    /// has no objective, and clears it when a tracker is saved.
    /// </summary>
    public Goal? Goal { get; set; }

    /// <summary>First day the activity is tracked.</summary>
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Optional deadline: the schedule stops and "Total" goals are measured up to this date.</summary>
    public DateOnly? Deadline { get; set; }

    /// <summary>
    /// Archived activity, or paused tracker (<see cref="IsTracker"/>): trackers have no archive, this flag is their
    /// "Paused" switch (off by default). Either way it leaves Today and the plans, and keeps its entries; a paused tracker
    /// shows faded at the end of the Track tab.
    /// </summary>
    public bool Archived { get; set; }

    /// <summary>Keeps the activity (entries and planned markers) off the calendar views.</summary>
    public bool HideFromCalendar { get; set; }

    /// <summary>Shown on Today every day, even when not planned that day (#143).</summary>
    public bool PinnedOnToday { get; set; }

    /// <summary>
    /// Measured every day without a "done" state (mood, water, cigarettes...): shown in the tracker row at the top of
    /// Today instead of the day's list. Trackers are listed and edited in the Track tab (<c>track/{id}</c>), not in Activities.
    /// </summary>
    public bool IsTracker { get; set; }

    /// <summary>
    /// Time of day at which to remind about the activity on days it is planned and not yet done.
    /// Null means no reminder. Activities only: trackers share one reminder in Settings (#103), and an older tracker's
    /// time moved there (<c>TrackerUpgrades.TrackerReminders</c>).
    /// </summary>
    public TimeOnly? ReminderTime { get; set; }

    public int SortOrder { get; set; }

    // ---------- Tracker options (#96). Optional in the JSON: older data reads with these defaults. ----------

    /// <summary>
    /// Quantity trackers: amount to reach each day (e.g. 8 glasses). Once today's total reaches it, the tracker shows a
    /// check (see <c>TrackerValue.GoalReached</c>); the total can keep going up. Null: no daily goal.
    /// A tracker has a goal or a <see cref="DailyLimit"/>, not both (#110): the editor shows the goal when an older
    /// tracker has both, and saving it drops the limit.
    /// </summary>
    public double? DailyGoal { get; set; }

    /// <summary>
    /// Quantity trackers: amount not to reach each day (e.g. 3 coffees). Once today's total reaches it, the tracker
    /// shows a cross (see <c>TrackerValue.LimitReached</c>); above it, it is over (<c>TrackerValue.IsOver</c>). Null: no limit.
    /// </summary>
    public double? DailyLimit { get; set; }

    /// <summary>
    /// Scale trackers: the tracker takes the color of the level picked that day (true, the default) instead of its own
    /// <see cref="Color"/>. For the circles on Today, the Track tab and the calendar background.
    /// </summary>
    public bool UseScaleColors { get; set; } = true;

    /// <summary>
    /// This tracker's value of the day tints the calendar days' background (e.g. Friday sad: a blue tint). At most one
    /// tracker has it: saving one with it set clears it on the others (see <c>TrackerService.CalendarBackgroundTracker</c>).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CalendarBackground { get; set; }

    /// <summary>
    /// Today: under the tracker's circle, only its <see cref="Icon"/> when it has one (true), or its icon and its
    /// <see cref="Name"/> (false, the default since #109).
    /// </summary>
    public bool ShowIconOnToday { get; set; }

    /// <summary>
    /// Trackers: how many past days of this tracker can still be edited ("Retroactive", 30 by default), counted back from
    /// today; 0 means only today. Editing a past day from the Track tab's week view comes with #114.
    /// Older data reads with the default.
    /// </summary>
    public int EditableDays { get; set; } = DefaultEditableDays;

    /// <summary>The default of <see cref="EditableDays"/>: a month back.</summary>
    public const int DefaultEditableDays = 30;

    /// <summary>
    /// Where the tracker's days come from instead of taps: <see cref="StepsSource"/> for the phone's step counter (#193).
    /// Null for every other tracker. An optional field: older apps ignore it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Source { get; set; }

    /// <summary>The <see cref="Source"/> of a Steps tracker (#193).</summary>
    public const string StepsSource = "steps";

    /// <summary>A Steps tracker (#193): fed by the phone's step counter.</summary>
    [JsonIgnore]
    public bool IsSteps => Source == StepsSource;

    /// <summary>
    /// Quantity trackers: a second, higher goal of the day (#193), e.g. 10,000 steps over a <see cref="DailyGoal"/> of
    /// 6,000. Null: none. An optional field: older apps ignore it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? DailyStretchGoal { get; set; }

    public ActivityOption? FindOption(string? optionId) =>
        optionId is null ? null : Options.FirstOrDefault(o => o.Id == optionId);
}

/// <summary>One choice of a <see cref="ActivityKind.Scale"/> activity (e.g. "😄 Great").</summary>
public sealed class ActivityOption
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    public string Label { get; set; } = "";

    public string Icon { get; set; } = "🙂";

    public string Color { get; set; } = "#22c55e";

    /// <summary>Numeric score used for averages and the heatmap (higher = better).</summary>
    public double Score { get; set; }
}
