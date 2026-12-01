using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// Trackers as their own category (#95) on a phone: edited from the Track tab, turned inactive instead of archived,
/// and old links to the activity editor still open them.
/// </summary>
[Collection(E2ECollection.Name)]
public class TrackerJourneyTests(AppFixture app)
{
    internal static async Task AssertFitsAsync(IPage page)
    {
        var wide = await page.EvaluateAsync<string[]>(@"() => {
            const w = document.documentElement.clientWidth;
            return [...document.querySelectorAll('body *')]
                .filter(e => e.getBoundingClientRect().right > w + 0.5)
                .map(e => e.tagName.toLowerCase() + (e.className ? '.' + String(e.className).trim().replace(/\s+/g, '.') : '') + ' ' + Math.round(e.getBoundingClientRect().right) + 'px');
        }");
        Assert.True(wide.Length == 0, "Wider than the phone: " + string.Join(", ", wide));
        Assert.False(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth"));
    }

    [E2EFact]
    public async Task An_inactive_tracker_leaves_today_and_is_faded_at_the_end_of_track()
    {
        var page = await app.NewPageAsync("track");
        await page.SetViewportSizeAsync(320, 780);

        await page.GetByTestId("tracker-list").Locator(".activity-info").Filter(new() { HasText = "Mood" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/track/[0-9a-f-]{36}$"));
        var moodUrl = page.Url;
        await AssertFitsAsync(page);
        await page.GetByTestId("tracker-active").UncheckAsync();
        await page.GetByTestId("tracker-save").ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/track$"));
        await Expect(page.GetByTestId("inactive-trackers")).ToContainTextAsync("Mood");
        await Expect(page.GetByTestId("inactive-trackers").Locator(".activity-row")).ToHaveClassAsync(new Regex(@"\barchived\b"));
        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await Expect(page.GetByTestId("tracker")).ToHaveCountAsync(0);

        // A bookmark of the activity editor from before still opens the tracker.
        await page.GotoAsync(moodUrl.Replace("/track/", "/activities/"));
        await Expect(page).ToHaveURLAsync(moodUrl);
        await Expect(page.GetByTestId("tracker-active")).Not.ToBeCheckedAsync();
    }
}
