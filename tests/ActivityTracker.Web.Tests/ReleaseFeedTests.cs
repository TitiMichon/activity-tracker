using System.Net;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Services;

namespace ActivityTracker.Web.Tests;

/// <summary>The github.com feed used when api.github.com cannot be reached (#86).</summary>
public class ReleaseFeedTests
{
    private const string Feed = """
        <?xml version="1.0" encoding="UTF-8"?>
        <feed xmlns="http://www.w3.org/2005/Atom">
          <entry>
            <id>tag:github.com,2008:Repository/1/v1.3.3-dev.75</id>
            <updated>2026-11-29T21:18:23Z</updated>
            <link rel="alternate" type="text/html" href="https://github.com/TitiMichon/activity-tracker/releases/tag/v1.3.3-dev.75"/>
            <title>Dev build 1.3.3-dev.75</title>
          </entry>
          <entry>
            <link rel="alternate" type="text/html" href="https://github.com/TitiMichon/activity-tracker/releases/tag/v1.3.2"/>
            <title>Activity Tracker v1.3.2</title>
          </entry>
          <entry>
            <link rel="alternate" type="text/html" href="https://github.com/TitiMichon/activity-tracker/releases/tag/v1.3.10"/>
            <title>v1.3.10, a tag without a release</title>
          </entry>
          <entry>
            <link rel="alternate" type="text/html" href="https://github.com/TitiMichon/activity-tracker/releases/tag/nightly"/>
          </entry>
          <entry>
            <link rel="alternate" type="text/html" href="https://github.com/TitiMichon/activity-tracker/releases/tag/v1.2.0"/>
          </entry>
        </feed>
        """;

    [Fact]
    public void Feed_gives_versions_with_their_expected_apk_and_skips_odd_tags()
    {
        var releases = GitHubReleaseFeed.Parse(Feed);

        Assert.Equal(["v1.3.3-dev.75", "v1.3.2", "v1.3.10", "v1.2.0"], releases.Select(r => r.Tag));
        Assert.True(releases[0].IsPrerelease);
        Assert.False(releases[1].IsPrerelease);
        Assert.Equal("https://github.com/TitiMichon/activity-tracker/releases/download/v1.3.2/activity-tracker-v1.3.2.apk", releases[1].ApkUrl);
        Assert.Equal(new DateTimeOffset(2026, 11, 29, 21, 18, 23, TimeSpan.Zero), releases[0].PublishedAt);
    }

    [Fact]
    public async Task Only_versions_whose_apk_exists_are_offered_down_to_the_newest_release()
    {
        var handler = new StubHandler(request => request.Method == HttpMethod.Get
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Feed) }
            : new HttpResponseMessage(request.RequestUri!.AbsolutePath.Contains("v1.3.10") ? HttpStatusCode.NotFound : HttpStatusCode.Found));
        var feed = new GitHubReleaseFeed(new HttpClient(handler) { BaseAddress = new Uri("https://github.com/") });

        var releases = await feed.GetReleasesAsync();

        // v1.3.10 is a tag without an APK; v1.3.2 is the newest release, so v1.2.0 is not even checked.
        Assert.Equal(["v1.3.3-dev.75", "v1.3.2"], releases.Select(r => r.Tag));
        Assert.DoesNotContain(handler.Requests, r => r.Contains("v1.2.0"));
        Assert.Equal("v1.3.2", AppUpdates.Newest(releases, SemVersion.Parse("1.2.0"), UpdateChannel.Stable)!.Tag);
    }

    [Fact]
    public async Task The_feed_is_used_when_the_api_cannot_be_reached()
    {
        var api = new FakeReleaseSource { Failure = new HttpRequestException("Connection failure", new IOException("Unable to resolve host \"api.github.com\"")) };
        var feed = new FakeReleaseSource();
        feed.Releases.Add(new AppRelease(SemVersion.Parse("1.3.2"), "v1.3.2", false, "https://x/a.apk"));

        var releases = await new FallbackReleaseSource(api, feed).GetReleasesAsync();

        Assert.Equal("v1.3.2", Assert.Single(releases).Tag);
        Assert.Equal(1, feed.Calls);
    }

    [Fact]
    public async Task The_feed_is_not_asked_when_the_api_answers()
    {
        var api = new FakeReleaseSource();
        var feed = new FakeReleaseSource();

        await new FallbackReleaseSource(api, feed).GetReleasesAsync();

        Assert.Equal(0, feed.Calls);
    }

    [Fact]
    public async Task When_both_fail_each_host_says_why()
    {
        var api = new FakeReleaseSource { Failure = new HttpRequestException("Connection failure", new IOException("Unable to resolve host \"api.github.com\"")) };
        var feed = new FakeReleaseSource { Failure = new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden) };

        var ex = await Assert.ThrowsAsync<GitHubUnreachableException>(() => new FallbackReleaseSource(api, feed).GetReleasesAsync());

        Assert.Equal("api.github.com: Unable to resolve host \"api.github.com\" · github.com: HTTP 403", ex.Details);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add($"{request.Method} {request.RequestUri}");
            return Task.FromResult(respond(request));
        }
    }
}
