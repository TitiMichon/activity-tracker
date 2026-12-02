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

    /// <summary>The "activity" query value of the heatmap's "All" chip (#119): no value means the first activity.</summary>
    public const string AllActivities = "all";

    /// <summary>
    /// Where an old heatmap link goes (<c>heatmap?…</c>, <c>calendar?view=heatmap&amp;…</c>): the Activities tab's stats
    /// (#119), keeping its options (activity, range, separate, grid). Without an activity it showed all of them, so it
    /// still does.
    /// </summary>
    /// <param name="query">The old link's query, with or without its leading "?".</param>
    public static string HeatmapRedirect(string? query)
    {
        var kept = (query ?? "").TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Split('=')[0] is "activity" or "range" or "separate" or "grid")
            .ToList();
        if (!kept.Any(p => p.StartsWith("activity=", StringComparison.Ordinal) && p.Length > "activity=".Length))
        {
            kept.RemoveAll(p => p.Split('=')[0] == "activity");
            kept.Insert(0, $"activity={AllActivities}");
        }

        return "activities?view=stats&" + string.Join('&', kept);
    }

    private static string Query(string? from) =>
        string.IsNullOrEmpty(from) ? "" : $"?from={Uri.EscapeDataString(from)}";
}
