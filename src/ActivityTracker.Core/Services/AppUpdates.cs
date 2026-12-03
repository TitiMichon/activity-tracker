namespace ActivityTracker.Core.Services;

/// <summary>A published version of the app with its Android package.</summary>
public sealed record AppRelease(SemVersion Version, string Tag, bool IsPrerelease, string? ApkUrl, string? Notes = null, DateTimeOffset? PublishedAt = null);

public static class AppUpdates
{
    /// <summary>
    /// The newest release that is newer than <paramref name="current"/> and has an APK, if any. Pre-releases (the dev
    /// builds published until #147) are never offered.
    /// </summary>
    public static AppRelease? Newest(IEnumerable<AppRelease> releases, SemVersion current) =>
        releases
            .Where(r => r.ApkUrl is not null && r.Version > current)
            .Where(r => !(r.IsPrerelease || r.Version.IsPrerelease))
            .OrderByDescending(r => r.Version)
            .FirstOrDefault();
}
