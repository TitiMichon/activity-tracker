using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Where an activity or a tracker is edited. Trackers have their own, simpler editor (<c>track/{id}</c>, the old Track
/// tab's address, #339); planned activities stay under Activities (<c>activities/{id}</c>).
/// </summary>
public static class ActivityLinks
{
    /// <summary>The editor of <paramref name="activity"/>; <paramref name="from"/> ("today") is kept as <c>?from=</c>.</summary>
    public static string Editor(Activity activity, string? from = null) =>
        (activity.IsTracker ? $"track/{activity.Id}" : $"activities/{activity.Id}") + Query(from);

    /// <summary>The editor of a new tracker.</summary>
    public static string NewTracker(string? from = null) => "track/new" + Query(from);

    /// <summary>
    /// Where an old heatmap link goes (<c>heatmap?…</c>, <c>calendar?view=heatmap&amp;…</c>): the heatmaps of the
    /// Activities tab (#125), one per activity, keeping the period and Days / Hours (range, grid). The other options
    /// (an activity, a group, one per activity) are gone with the pickers.
    /// </summary>
    /// <param name="query">The old link's query, with or without its leading "?".</param>
    public static string HeatmapRedirect(string? query)
    {
        var kept = (query ?? "").TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Split('=')[0] is "range" or "grid" && p.Split('=')[^1].Length > 0)
            .Prepend("view=stats");
        return "activities?" + string.Join('&', kept);
    }

    private static string Query(string? from) =>
        string.IsNullOrEmpty(from) ? "" : $"?from={Uri.EscapeDataString(from)}";
}
