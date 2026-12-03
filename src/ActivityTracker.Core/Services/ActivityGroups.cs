using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>A group and its activities, in the user's order; <see cref="Group"/> is null for the ungrouped ones.</summary>
public sealed record GroupSection(ActivityGroup? Group, IReadOnlyList<Activity> Activities);

/// <summary>
/// Groups of activities (Health, Learning, Home...), no longer made in the app (#124): older data keeps them as a
/// filter of the calendar. An activity whose group no longer exists (e.g. an edited backup) counts as ungrouped.
/// </summary>
public static class ActivityGroups
{
    /// <summary>
    /// Prefix of a group in the calendar's "activity" query value (<c>group-&lt;id&gt;</c>), so that one filter selects
    /// either an activity or a group.
    /// </summary>
    public const string KeyPrefix = "group-";

    public static string Key(Guid groupId) => KeyPrefix + groupId;

    /// <summary>The group id of a filter value written by <see cref="Key"/>, null for anything else.</summary>
    public static Guid? ParseKey(string? value) =>
        value is not null && value.StartsWith(KeyPrefix, StringComparison.Ordinal) && Guid.TryParse(value[KeyPrefix.Length..], out var id)
            ? id
            : null;

    /// <summary>Groups in name order.</summary>
    public static IReadOnlyList<ActivityGroup> Ordered(IEnumerable<ActivityGroup> groups) =>
        groups.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>
    /// The activities split by group: one section per group that has some of them (in name order), then the ungrouped
    /// ones. Activities keep their order inside a section; empty sections are left out.
    /// </summary>
    public static IReadOnlyList<GroupSection> Sections(IEnumerable<Activity> activities, IEnumerable<ActivityGroup> groups)
    {
        var list = activities.ToList();
        var ordered = Ordered(groups);
        var known = ordered.Select(g => g.Id).ToHashSet();
        var sections = ordered
            .Select(g => new GroupSection(g, list.Where(a => a.GroupId == g.Id).ToList()))
            .Where(s => s.Activities.Count > 0)
            .ToList();
        var ungrouped = list.Where(a => a.GroupId is not { } id || !known.Contains(id)).ToList();
        if (ungrouped.Count > 0)
        {
            sections.Add(new GroupSection(null, ungrouped));
        }

        return sections;
    }

    /// <summary>
    /// Why <paramref name="name"/> cannot name a group (empty, or already the name of another one, ignoring case);
    /// null when it can. <paramref name="exceptId"/> is the group being renamed.
    /// </summary>
    public static string? Validate(string? name, IEnumerable<ActivityGroup> groups, Guid? exceptId = null)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return "A group needs a name.";
        }

        return groups.Any(g => g.Id != exceptId && string.Equals(g.Name.Trim(), trimmed, StringComparison.CurrentCultureIgnoreCase))
            ? $"There is already a group named {trimmed}."
            : null;
    }
}
