using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// The Activities tab (#124, #125) on a small phone (320px, wide fonts), light and dark: the v1.6.0 list, reordered by
/// the grip (kept after a reload), the dotted block with the templates under it, a swipe to the second panel (heatmaps,
/// stats, objectives), and an old heatmap link.
/// </summary>
[Collection(E2ECollection.Name)]
public class ActivitiesJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task List_heatmaps_stats_and_objectives_on_a_small_phone()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);
        await ActivityPages.AddAsync(page, app.BaseUrl, "Run");
        await ActivityPages.AddAsync(page, app.BaseUrl, "Reading a long book in the evening");
        await page.GetByRole(AriaRole.Link, new() { Name = "Today", Exact = true }).ClickAsync();
        await UserJourneyTests.LogOnTodayAsync(page, "Run");
        await Expect(page.GetByTestId("day-activity").Filter(new() { HasText = "Run" }).GetByTestId("step-total")).ToHaveTextAsync("30 min");

        // The list, the default: the rows, then the dotted block to add one, blank or from a template.
        await page.GetByRole(AriaRole.Link, new() { Name = "Activities" }).ClickAsync();
        await TrackerJourneyTests.UseWideFontAsync(page);
        await Expect(page.GetByTestId("activities-view-list")).ToHaveAttributeAsync("aria-pressed", "true");
        var names = page.GetByTestId("activity-row").Locator("strong");
        await Expect(names).ToHaveTextAsync(["Run", "Reading a long book in the evening"]);
        await Expect(page.GetByTestId("activity-add").GetByTestId("activity-new")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("activity-add").GetByTestId("template-sport")).ToBeVisibleAsync();
        await TrackerJourneyTests.AssertFitsAsync(page);

        // The grip drags the book above Run; the order is kept after a reload.
        await page.WaitForFunctionAsync("() => document.getAnimations().length === 0");
        var grips = page.GetByTestId("activity-grip");
        var from = (await grips.Nth(1).BoundingBoxAsync())!;
        var to = (await grips.Nth(0).BoundingBoxAsync())!;
        var x = from.X + (from.Width / 2);
        await page.Mouse.MoveAsync(x, from.Y + (from.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, to.Y + 2, new() { Steps = 10 });
        await page.Mouse.UpAsync();
        await Expect(names).ToHaveTextAsync(["Reading a long book in the evening", "Run"]);
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities$")); // a drag is not a swipe
        await page.ReloadAsync();
        await Expect(names).ToHaveTextAsync(["Reading a long book in the evening", "Run"]);

        // The dark theme: other colors, the same layout.
        var row = page.GetByTestId("activity-row").First;
        var light = await row.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        Assert.NotEqual(light, await row.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
        await TrackerJourneyTests.AssertFitsAsync(page);

        // A swipe to the left (a mouse drag here) brings the trackers (#339), another one the stats.
        foreach (var view in new[] { "trackers", "stats" })
        {
            await page.WaitForFunctionAsync("() => document.getAnimations().length === 0");
            await page.Mouse.MoveAsync(280, 700);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(40, 705, new() { Steps = 8 });
            await page.Mouse.UpAsync();
            await Expect(page).ToHaveURLAsync(new Regex($@"/activities\?view={view}$"));
        }

        await TrackerJourneyTests.UseWideFontAsync(page);
        await page.WaitForFunctionAsync("() => document.getAnimations().length === 0"); // the panel has slid in

        // Heatmap, the default: one per activity, in the list's order, with Day / Hour and the period right above.
        var heatmaps = page.GetByTestId("heatmap-panel").Locator(".heatmap-name");
        await Expect(heatmaps).ToHaveTextAsync(["Reading a long book in the evening", "Run"]);
        await Expect(page.GetByTestId("heatmap-settings")).ToHaveCountAsync(0);
        await Expect(page.Locator(".heatmap-legend")).ToHaveCountAsync(0); // the scales read on their own (#126)
        await TrackerJourneyTests.AssertFitsAsync(page);
        await page.GetByTestId("heatmap-range").SelectOptionAsync("30d");
        await Expect(page).ToHaveURLAsync(new Regex(@"range=30d"));
        await TrackerJourneyTests.AssertFitsAsync(page);
        await page.GetByTestId("heatmap-hours").ClickAsync();
        await Expect(page.GetByTestId("week-hour-panel")).ToHaveCountAsync(2);
        await TrackerJourneyTests.AssertFitsAsync(page);

        // Stats: a compact card each; Objectives: 7 a week each, the new activities' default (#271).
        await page.GetByTestId("insights-stats").ClickAsync();
        await Expect(page.GetByTestId("activity-stats")).ToHaveCountAsync(2);
        await Expect(page.GetByTestId("activity-stats").Last.GetByTestId("stat-current-streak")).ToHaveTextAsync("1");
        await TrackerJourneyTests.AssertFitsAsync(page);
        await page.GetByTestId("insights-objectives").ClickAsync();
        await Expect(page.GetByTestId("objectives")).ToBeVisibleAsync();
        await TrackerJourneyTests.AssertFitsAsync(page);

        // An old heatmap link opens the heatmaps.
        await page.GotoAsync(app.BaseUrl + "calendar?view=heatmap&activity=tasks&range=2026");
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=stats&range=2026$"));
        await Expect(page.GetByTestId("heatmap-panel")).ToHaveCountAsync(2);
    }
}
