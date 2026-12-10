using System.Net;
using System.Xml.Linq;
using ActivityTracker.Core.Services;

namespace ActivityTracker.UI.Services;

/// <summary>
/// Reads the versions from the public releases feed on github.com (no API). Used when api.github.com cannot be
/// reached: some phones, DNS filters or ad-blockers block the API host while github.com still works.
/// The feed also lists tags that have no release, so an APK is only offered once its download is confirmed.
/// </summary>
public sealed class GitHubReleaseFeed(HttpClient http) : IReleaseSource
{
    /// <summary>How many of the newest versions are checked for an APK at most.</summary>
    public const int MaxChecks = 8;

    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";

    public static HttpClient CreateClient()
    {
        var http = new HttpClient { BaseAddress = new Uri("https://github.com/"), Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.Add(new System.Net.Http.Headers.ProductInfoHeaderValue("ActivityTracker", AppInfo.Version));
        return http;
    }

    /// <summary>Where a version's APK is published (same name for releases and dev builds).</summary>
    public static string ApkUrl(string tag) =>
        $"https://github.com/{GitHubReleases.Repository}/releases/download/{tag}/activity-tracker-{tag}.apk";

    /// <summary>Where a version's Windows app is published (#309).</summary>
    public static string WindowsZipUrl(string tag) =>
        $"https://github.com/{GitHubReleases.Repository}/releases/download/{tag}/activity-tracker-{tag}-windows.zip";

    public async Task<IReadOnlyList<AppRelease>> GetReleasesAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync($"{GitHubReleases.Repository}/releases.atom", cancellationToken);
        response.EnsureSuccessStatusCode();
        var xml = await response.Content.ReadAsStringAsync(cancellationToken);
        var candidates = Parse(xml).OrderByDescending(r => r.Version).ToList();

        // Keep only versions whose APK exists, newest first, until both channels have their newest one.
        var result = new List<AppRelease>();
        foreach (var release in candidates.Take(MaxChecks))
        {
            if (await ApkExistsAsync(release.ApkUrl!, cancellationToken))
            {
                result.Add(release);
                if (!release.IsPrerelease)
                {
                    break; // the newest release: older ones are never offered
                }
            }
        }

        return result;
    }

    /// <summary>Turns the Atom feed into versions with their expected APK; entries that are not versions are skipped.</summary>
    public static IReadOnlyList<AppRelease> Parse(string xml)
    {
        var result = new List<AppRelease>();
        foreach (var entry in XDocument.Parse(xml).Root?.Elements(Atom + "entry") ?? [])
        {
            var href = entry.Elements(Atom + "link").Select(l => (string?)l.Attribute("href")).FirstOrDefault(h => h is not null);
            var tag = href?[(href.LastIndexOf('/') + 1)..];
            if (!SemVersion.TryParse(tag, out var version))
            {
                continue;
            }

            DateTimeOffset? updated = DateTimeOffset.TryParse((string?)entry.Element(Atom + "updated"), out var at) ? at : null;
            result.Add(new AppRelease(version, tag!, version.IsPrerelease, ApkUrl(tag!), null, updated));
        }

        return result;
    }

    private async Task<bool> ApkExistsAsync(string url, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, url);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        return response.IsSuccessStatusCode || response.StatusCode is HttpStatusCode.Found or HttpStatusCode.Redirect;
    }
}

/// <summary>GitHub could be reached neither through the API nor through github.com.</summary>
public sealed class GitHubUnreachableException(string details, Exception inner) : HttpRequestException("Could not reach GitHub.", inner)
{
    /// <summary>What each host answered, e.g. "api.github.com: Unable to resolve host · github.com: …".</summary>
    public string Details { get; } = details;
}

/// <summary>Asks the GitHub API first and falls back to the github.com feed when the API cannot be reached or is rate limited.</summary>
public sealed class FallbackReleaseSource(IReleaseSource primary, IReleaseSource fallback) : IReleaseSource
{
    public async Task<IReadOnlyList<AppRelease>> GetReleasesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await primary.GetReleasesAsync(cancellationToken);
        }
        catch (Exception first) when (first is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            try
            {
                return await fallback.GetReleasesAsync(cancellationToken);
            }
            catch (Exception second) when (second is HttpRequestException or TaskCanceledException or System.Xml.XmlException)
            {
                throw new GitHubUnreachableException($"api.github.com: {Reason(first)} · github.com: {Reason(second)}", second);
            }
        }
    }

    private static string Reason(Exception ex)
    {
        if (ex is TaskCanceledException)
        {
            return "no answer within 20 seconds";
        }

        if (ex is HttpRequestException { StatusCode: { } status })
        {
            return $"HTTP {(int)status}";
        }

        while (ex.InnerException is { } inner)
        {
            ex = inner;
        }

        return ex.Message;
    }
}
