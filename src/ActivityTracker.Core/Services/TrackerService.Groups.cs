using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    /// <summary>The groups of activities, in name order.</summary>
    public IReadOnlyList<ActivityGroup> Groups => ActivityGroups.Ordered(_data.Groups);

    public ActivityGroup? GetGroup(Guid id) => _data.Groups.FirstOrDefault(g => g.Id == id);

    /// <summary>The group of an activity, null when it has none (or it no longer exists).</summary>
    public ActivityGroup? GroupOf(Activity activity) => activity.GroupId is { } id ? GetGroup(id) : null;

    /// <summary>Adds a group; a name that already exists (ignoring case) returns that group instead.</summary>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public async Task<ActivityGroup> AddGroupAsync(string name)
    {
        var trimmed = name?.Trim() ?? "";
        var existing = _data.Groups.FirstOrDefault(g => string.Equals(g.Name.Trim(), trimmed, StringComparison.CurrentCultureIgnoreCase));
        if (existing is not null && trimmed.Length > 0)
        {
            return existing;
        }

        if (ActivityGroups.Validate(trimmed, _data.Groups) is { } error)
        {
            throw new ArgumentException(error, nameof(name));
        }

        var group = new ActivityGroup { Name = trimmed };
        _data.Groups.Add(group);
        await PersistAsync();
        return group;
    }

}
