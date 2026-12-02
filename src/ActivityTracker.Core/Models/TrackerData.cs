namespace ActivityTracker.Core.Models;

/// <summary>Everything the app persists. Serialized as a single JSON document.</summary>
public sealed class TrackerData
{
    /// <summary>
    /// Version of the saved format. Bump it with a step in <c>TrackerMigrations</c> whenever saved data
    /// must change shape. History: 1 = activities and entries (v1.0), 2 = tasks (v1.2).
    /// </summary>
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public TrackerSettings Settings { get; set; } = new();

    public List<Activity> Activities { get; set; } = [];

    public List<Entry> Entries { get; set; } = [];

    public List<TaskItem> Tasks { get; set; } = [];

    /// <summary>Groups of activities (an optional field: older apps ignore it).</summary>
    public List<ActivityGroup> Groups { get; set; } = [];

    /// <summary>
    /// One-time upgrades of the content already applied (see <c>TrackerUpgrades</c>), e.g. <c>mood-tracker</c>.
    /// An optional field: older apps ignore it, and data without it gets every upgrade once.
    /// </summary>
    public List<string> Upgrades { get; set; } = [];

    /// <summary>
    /// A note per day, written in the calendar's day panel (#115): it belongs to the day, not to an activity or a tracker.
    /// An optional field: older apps ignore it. Saved as <c>"notes": { "2026-11-16": "…" }</c>.
    /// </summary>
    public Dictionary<DateOnly, string> Notes { get; set; } = new();
}

public sealed class TrackerSettings
{
    public DayOfWeek FirstDayOfWeek { get; set; } = DayOfWeek.Monday;
}
