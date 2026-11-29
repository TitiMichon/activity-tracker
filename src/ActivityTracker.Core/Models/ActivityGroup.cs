namespace ActivityTracker.Core.Models;

/// <summary>
/// A group of activities (Health, Learning, Home...) to fold lists and filter the calendar and the heatmap.
/// Activities point to it with <see cref="Activity.GroupId"/>; deleting it keeps them, without group.
/// </summary>
public sealed class ActivityGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "";

    /// <summary>The group is folded in the Activities and Track lists.</summary>
    public bool Folded { get; set; }
}
