using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Where an activity or a tracker is edited. Trackers have their own editor under the Track tab (<c>track/{id}</c>);
/// planned activities stay under Activities (<c>activities/{id}</c>).
/// </summary>
public static class ActivityLinks
{
    /// <summary>The editor of <paramref name="activity"/>; <paramref name="from"/> ("today") is kept as <c>?from=</c>.</summary>
    public static string Editor(Activity activity, string? from = null) =>
        (activity.IsTracker ? $"track/{activity.Id}" : $"activities/{activity.Id}") + Query(from);

    /// <summary>The editor of a new tracker.</summary>
    public static string NewTracker(string? from = null) => "track/new" + Query(from);

    private static string Query(string? from) =>
        string.IsNullOrEmpty(from) ? "" : $"?from={Uri.EscapeDataString(from)}";
}
