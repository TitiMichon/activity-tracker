using System.Text.Json.Serialization;

namespace ActivityTracker.Core.Models;

/// <summary>
/// A to-do list of the Todo tab (#129). Today and Backlog always exist (fixed ids, see <see cref="TodayId"/> and
/// <see cref="BacklogId"/>): they are only saved here once they get colors. Other lists are made by the user.
/// </summary>
public sealed class TodoList
{
    public const int MaxNameLength = 60;

    /// <summary>"Things to do now": not a date. What stays unchecked at midnight follows <see cref="TodoSettings.AtMidnight"/>.</summary>
    public static readonly Guid TodayId = new("00000000-0000-0000-0000-00000000d001");

    /// <summary>Things to do some day. Tasks made before the lists (#129) are here.</summary>
    public static readonly Guid BacklogId = new("00000000-0000-0000-0000-00000000d002");

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "";

    /// <summary>Background of the list (its card and its page); null keeps the theme's.</summary>
    public string? Color { get; set; }

    /// <summary>Text of the list, also used by its items shown in Today and Backlog; null keeps the theme's.</summary>
    public string? TextColor { get; set; }

    /// <summary>
    /// Its place in the color presets (#148), 0 to 5: under a preset it takes that slot's color. Null once its color was
    /// picked by hand, which then stays whatever the preset. An optional field: older apps ignore it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ColorSlot { get; set; }

    /// <summary>
    /// While a preset paints it: the color it had before ("" for none), brought back by "My colors". Null otherwise.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OwnColor { get; set; }

    /// <summary>Items can still be checked, but nothing can be added, changed or deleted, and the list cannot be deleted.</summary>
    public bool Locked { get; set; }

    /// <summary>Shown on Today as a card with its items (#143). Not for Today itself.</summary>
    public bool PinnedOnToday { get; set; }

    /// <summary>
    /// A routine (#291) instead of a plain list: its elements and their cares, whose to-dos come by themselves. Null for a
    /// plain list. An optional field: older apps ignore it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RoutineItem>? Routine { get; set; }

    /// <summary>The icon before its name (#291); null for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Icon { get; set; }

    [JsonIgnore]
    public bool IsRoutine => Routine is not null;

    /// <summary>A routine's tasks shown in the calendar (#298), with its icon. An optional field: older apps ignore it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ShowInCalendar { get; set; }

    public static bool IsBuiltIn(Guid id) => id == TodayId || id == BacklogId;
}

/// <summary>What happens at midnight to the items still unchecked in Today.</summary>
public enum TodayAtMidnight
{
    /// <summary>They stay in Today.</summary>
    Keep,

    /// <summary>They go to Backlog (items of other lists lose their view in Today and get one in Backlog).</summary>
    ToBacklog,
}

/// <summary>Settings of the Todo tab (#129). An optional field: older data reads as the defaults.</summary>
public sealed class TodoSettings
{
    public TodayAtMidnight AtMidnight { get; set; } = TodayAtMidnight.Keep;

    /// <summary>The last day the midnight change ran for (see <c>TodoLists.Rollover</c>); null before the first.</summary>
    public DateOnly? LastDay { get; set; }
}
