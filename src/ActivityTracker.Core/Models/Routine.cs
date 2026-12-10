using System.Text.Json.Serialization;

namespace ActivityTracker.Core.Models;

/// <summary>
/// An element of a routine (#291), e.g. a plant of "Plants" or the treasury of an association: its name, its icon and
/// its cares.
/// </summary>
public sealed class RoutineItem
{
    public const int MaxNameLength = 60;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "";

    /// <summary>Its icon; empty for none (#294).</summary>
    public string Icon { get; set; } = "";

    public List<RoutineCare> Cares { get; set; } = [];
}

/// <summary>How a care of a routine repeats (#291).</summary>
public enum CareRepeat
{
    /// <summary>Every <see cref="RoutineCare.Every"/> days after it was last done.</summary>
    EveryDays,

    /// <summary>Every <see cref="RoutineCare.Every"/> weeks after it was last done.</summary>
    EveryWeeks,

    /// <summary>Every <see cref="RoutineCare.Every"/> months after it was last done.</summary>
    EveryMonths,

    /// <summary>On the <see cref="RoutineCare.Days"/> of every month (a day past the end of a month: its last day).</summary>
    DaysOfMonth,
}

/// <summary>
/// Something that comes back for an element of a routine (#291), e.g. water the begonia every 14 days. When it's due, a
/// to-do ("Water · Begonia") shows in Today until it's checked; checking it starts the next round.
/// </summary>
public sealed class RoutineCare
{
    public const int MaxNameLength = 60;
    public const int MaxEvery = 366;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "";

    public CareRepeat Repeat { get; set; } = CareRepeat.EveryDays;

    /// <summary>For the "every N" repeats: N, from 1.</summary>
    public int Every { get; set; } = 7;

    /// <summary>For <see cref="CareRepeat.DaysOfMonth"/>: the days, 1 to 31.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? Days { get; set; }

    /// <summary>The first day it's due, until it's done once.</summary>
    public DateOnly StartDate { get; set; }
}
