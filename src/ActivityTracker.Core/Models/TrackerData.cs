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

    /// <summary>
    /// The to-do lists made by the user, in their order, and Today and Backlog once they have colors (#129).
    /// An optional field: older apps ignore it.
    /// </summary>
    public List<TodoList> Lists { get; set; } = [];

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

    /// <summary>The calendar's events (#248). An optional field: older apps ignore it.</summary>
    public List<CalendarEvent> Events { get; set; } = [];

    /// <summary>Rewards collected by hand (#249): the weekly objectives' coins tapped. An optional field.</summary>
    public List<Claim> Claims { get; set; } = [];

    /// <summary>What was bought with gold (#236); null before the first purchase. An optional field: older apps ignore it.</summary>
    public ShopData? Shop { get; set; }
}

/// <summary>A reward collected (#249), e.g. <c>objective:{activity}:{week}</c>.</summary>
public sealed class Claim
{
    public string Id { get; set; } = "";

    public DateTime At { get; set; }
}

/// <summary>The shop (#236): what was bought, and gold given by the test commands.</summary>
public sealed class ShopData
{
    /// <summary>Bought presets and themes, e.g. <c>look:ocean</c>, <c>theme:leopard</c>.</summary>
    public List<Purchase> Bought { get; set; } = [];

    /// <summary>Gold given on top of the gold earned (the <c>give me credit</c> test command).</summary>
    public int Bonus { get; set; }

    /// <summary>XP given on top of the XP earned (the <c>level up</c> test command, #280).</summary>
    public int BonusXp { get; set; }

    /// <summary>
    /// The shop's items already seen (#269), e.g. <c>look:ocean</c>: one not in it came with an update and is new. Null
    /// until the app first notes them, so what was there before isn't new.
    /// </summary>
    public List<string>? Seen { get; set; }

    /// <summary>The props bought that are shown on the app (#262), by id.</summary>
    public List<string> Shown { get; set; } = [];
}

/// <summary>A preset or a theme bought, at the price paid.</summary>
public sealed class Purchase
{
    public string Id { get; set; } = "";

    public int Price { get; set; }

    public DateTime At { get; set; }
}

public sealed class TrackerSettings
{
    public DayOfWeek FirstDayOfWeek { get; set; } = DayOfWeek.Monday;

    /// <summary>One reminder a day for the trackers with nothing logged (#103). An optional field: older data reads as off.</summary>
    public TrackerReminderSettings TrackerReminders { get; set; } = new();

    /// <summary>The Todo tab's settings (#129). An optional field: older data reads as the defaults.</summary>
    public TodoSettings Todo { get; set; } = new();

    /// <summary>
    /// The color preset in use (#148, see <c>ColorPresets</c>); null for "My colors", <c>mine</c> for "My colors" with
    /// colors of your own (<see cref="MyColors"/>, #225). An optional field.
    /// </summary>
    public string? Look { get; set; }

    /// <summary>The colors you picked for "My colors" (#225); null for the app's own. An optional field.</summary>
    public MyColors? MyColors { get; set; }

    /// <summary>The theme in use (#150, see <c>ThemeCatalog</c>), drawn with the colors of <see cref="Look"/>; null for none.</summary>
    public string? Theme { get; set; }
}

/// <summary>Your own color preset (#225): the app's colors and the six item colors, picked on the Looks page.</summary>
public sealed class MyColors
{
    public string Background { get; set; } = "#f6f6fa";

    public string Surface { get; set; } = "#ffffff";

    public string Text { get; set; } = "#1b1b24";

    public string Accent { get; set; } = "#4f46e5";

    /// <summary>The six item colors, slot 0 to 5.</summary>
    public List<string> Palette { get; set; } = ["#ef4444", "#f59e0b", "#22c55e", "#0ea5e9", "#8b5cf6", "#ec4899"];
}

/// <summary>When the daily tracker reminder (#103) comes.</summary>
public enum TrackerReminderMode
{
    /// <summary><see cref="TrackerReminderSettings.HoursBefore"/> hours before midnight.</summary>
    BeforeEndOfDay,

    /// <summary>At <see cref="TrackerReminderSettings.AtHour"/> o'clock.</summary>
    AtHour,
}

/// <summary>
/// Settings → Reminders (#103): off by default; when on, active trackers with nothing logged today are reminded once a
/// day, some hours before the end of the day or at a set hour. Each choice keeps its own number.
/// </summary>
public sealed class TrackerReminderSettings
{
    public bool Enabled { get; set; }

    public TrackerReminderMode Mode { get; set; } = TrackerReminderMode.BeforeEndOfDay;

    /// <summary>1 to 23: 2 means 22:00.</summary>
    public int HoursBefore { get; set; } = 2;

    /// <summary>0 to 23.</summary>
    public int AtHour { get; set; } = 20;
}
