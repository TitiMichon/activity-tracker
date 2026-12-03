namespace ActivityTracker.Core.Models;

/// <summary>
/// A group of activities (Health, Learning, Home...), no longer made in the app (#124): older data keeps them as a
/// filter of the calendar. Activities point to it with <see cref="Activity.GroupId"/>.
/// </summary>
public sealed class ActivityGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "";

    /// <summary>Folded in the old grouped lists; kept so older data round-trips.</summary>
    public bool Folded { get; set; }
}
