using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// Trackers as their own category (#95) on a phone: edited from the Track tab (a long press on a block, #98), turned
/// inactive instead of archived, and old links to the activity editor still open them.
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

    /// <summary>Wider fonts, like on Linux: what fits with them fits everywhere.</summary>
    internal static Task UseWideFontAsync(IPage page) =>
        page.AddStyleTagAsync(new() { Content = "* { font-family: Verdana, 'DejaVu Sans', sans-serif !important; }" });

    /// <summary>A long press on a block: the browser turns it into a context menu event, like a right click.</summary>
    internal static Task LongPressAsync(ILocator block) => block.ClickAsync(new() { Button = MouseButton.Right });

    [E2EFact]
    public async Task An_inactive_tracker_leaves_today_and_is_faded_at_the_end_of_track()
    {
        var page = await app.NewPageAsync("track");
        await page.SetViewportSizeAsync(320, 780);

        await LongPressAsync(page.GetByTestId("tracker-block").Filter(new() { HasText = "Mood" }));
        await Expect(page).ToHaveURLAsync(new Regex("/track/[0-9a-f-]{36}$"));
        var moodUrl = page.Url;
        await AssertFitsAsync(page);
        await page.GetByTestId("tracker-advanced").Locator("summary").ClickAsync();
        await AssertFitsAsync(page);
        await page.GetByTestId("tracker-active").UncheckAsync();
        await page.GetByTestId("tracker-save").ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/track$"));
        await Expect(page.GetByTestId("tracker-block-inactive")).ToContainTextAsync("Mood");
        await Expect(page.GetByTestId("tracker-block-inactive")).ToHaveClassAsync(new Regex(@"\binactive\b"));
        await Expect(page.GetByTestId("tracker-block")).ToHaveCountAsync(0);
        await AssertFitsAsync(page);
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
        await Expect(page.GetByTestId("tracker-blocks")).ToContainTextAsync("Energy");
    }

    [E2EFact]
    public async Task Blocks_log_from_the_track_tab_and_fit_a_small_phone()
    {
        var page = await app.NewPageAsync("track/new");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);

        await page.GetByTestId("tracker-icon").FillAsync("💧");
        await page.GetByTestId("tracker-name").FillAsync("Water with a long name");
        await page.GetByTestId("tracker-kind-Quantity").ClickAsync();
        await page.GetByTestId("tracker-goal").FillAsync("2");
        await page.GetByTestId("tracker-save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/track$"));
        await UseWideFontAsync(page);

        var water = page.GetByTestId("tracker-block").Filter(new() { HasText = "Water" });
        await water.GetByTestId("tracker-block-plus").ClickAsync();
        await water.GetByTestId("tracker-block-plus").ClickAsync();
        await Expect(water.GetByTestId("tracker-block-value")).ToHaveTextAsync("2/2");
        await Expect(water.GetByTestId("tracker-block-met")).ToBeVisibleAsync();
        await AssertFitsAsync(page);

        // Logged from Track, it shows on Today too.
        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await Expect(page.GetByTestId("tracker").Filter(new() { HasText = "Water" }).Locator(".tracker-circle")).ToHaveAttributeAsync("aria-label", new Regex("^Water with a long name: 2 of 2"));
    }

    [E2EFact]
    public async Task The_week_view_shows_each_tracker_day_and_fits_a_small_phone()
    {
        var page = await app.NewPageAsync("track");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);
        await page.GetByTestId("tracker-block").Filter(new() { HasText = "Mood" }).GetByTestId("tracker-block-plus").ClickAsync();

        await page.GetByTestId("track-view-week").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/track\?view=week$"));

        var mood = page.GetByTestId("tracker-week-row").Filter(new() { HasText = "Mood" });
        await Expect(mood.GetByTestId("tracker-week-day")).ToHaveCountAsync(7);
        await Expect(mood.Locator("[data-state=Level].today")).ToHaveCountAsync(1);
        await AssertFitsAsync(page);

        await page.GetByTestId("tracker-week-prev").ClickAsync();
        await Expect(mood.Locator("[data-state=Level]")).ToHaveCountAsync(0);
        await AssertFitsAsync(page);

        await page.GetByTestId("track-view-blocks").ClickAsync();
        await Expect(page.GetByTestId("tracker-blocks")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task The_stats_view_shows_a_heatmap_and_stats_and_fits_a_small_phone()
    {
        var page = await app.NewPageAsync("track");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);
        await page.GetByTestId("tracker-block").Filter(new() { HasText = "Mood" }).GetByTestId("tracker-block-plus").ClickAsync();

        await page.GetByTestId("track-view-stats").ClickAsync();
        await Expect(page.GetByTestId("tracker-stats-month").Locator(".hm-cell.today")).ToHaveAttributeAsync("data-level", "4");
        await Expect(page.GetByTestId("tracker-stats-periods").Locator(".ts-stat")).ToHaveCountAsync(3);
        await AssertFitsAsync(page);

        await page.GetByTestId("tracker-stats-settings").ClickAsync();
        await page.GetByTestId("tracker-stats-mode-weeks").ClickAsync();
        await Expect(page.GetByTestId("tracker-stats-weeks").Locator(".hm-cell.l4")).ToHaveCountAsync(1);
        await AssertFitsAsync(page);

        await page.GetByTestId("tracker-stats-mode-year").ClickAsync();
        await Expect(page.GetByTestId("heatmap")).ToBeVisibleAsync();
        await AssertFitsAsync(page);
    }
}
