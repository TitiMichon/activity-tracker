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
        await page.GetByTestId("tracker-advanced").Locator("summary").ClickAsync();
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
        await page.GetByTestId("tracker-advanced").Locator("summary").ClickAsync();
        await Expect(page.GetByTestId("tracker-active")).Not.ToBeCheckedAsync();
    }

    [E2EFact]
    public async Task A_quantity_tracker_is_made_in_a_few_taps_and_shows_a_check_at_its_goal()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);

        await page.GetByTestId("tracker-add").ClickAsync();
        await page.GetByTestId("tracker-icon").FillAsync("💧");
        await page.GetByTestId("tracker-name").FillAsync("Water");
        await page.GetByTestId("tracker-kind-Quantity").ClickAsync();
        await page.GetByTestId("tracker-unit").FillAsync("glasses");
        await page.GetByTestId("tracker-goal").FillAsync("2");
        await Expect(page.GetByTestId("tracker-active")).ToBeHiddenAsync(); // folded under Advanced
        await AssertFitsAsync(page);
        await page.GetByTestId("tracker-save").ClickAsync();

        var circle = page.GetByTestId("tracker").Filter(new() { HasText = "Water" }).Locator(".tracker-circle");
        await circle.ClickAsync();
        await circle.ClickAsync();
        await Expect(circle).ToHaveAttributeAsync("aria-label", "Water: 2 of 2, reached");
        await Expect(circle.GetByTestId("tracker-goal-mark")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task Scale_levels_reset_to_the_mood_scale_after_a_confirmation()
    {
        var page = await app.NewPageAsync("track/new");
        await page.SetViewportSizeAsync(320, 780);

        await page.GetByTestId("tracker-name").FillAsync("Energy");
        await page.GetByTestId("tracker-kind-Scale").ClickAsync();
        await Expect(page.GetByTestId("tracker-level")).ToHaveCountAsync(5);
        await AssertFitsAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove level 5" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Reset" }).ClickAsync();
        await Expect(page.GetByTestId("tracker-level")).ToHaveCountAsync(4);
        await page.GetByRole(AriaRole.Button, new() { Name = "Replace the levels?" }).ClickAsync();
        await Expect(page.GetByTestId("tracker-level")).ToHaveCountAsync(5);
        await page.GetByTestId("tracker-save").ClickAsync();
        await Expect(page.GetByTestId("tracker-list")).ToContainTextAsync("Energy");
    }
}
