using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// The Activities tab (#119) on a small phone (320px, wide fonts), light and dark: the week with a square per day, a
/// swipe to the list, reordering by the grip (kept everywhere), the stats with the heatmap and its card, and an old
/// heatmap link.
/// </summary>
[Collection(E2ECollection.Name)]
public class ActivitiesJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Week_list_and_stats_on_a_small_phone()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);
        await ActivityPages.AddAsync(page, app.BaseUrl, "Run");
        await ActivityPages.AddAsync(page, app.BaseUrl, "Reading a long book in the evening");
        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await UserJourneyTests.LogOnTodayAsync(page, "Run");
        await Expect(page.Locator(".toast")).ToContainTextAsync("Run");

        // The week, the default: today's square of Run is done.
        await page.GetByRole(AriaRole.Link, new() { Name = "Activities" }).ClickAsync();
        await TrackerJourneyTests.UseWideFontAsync(page);
        await Expect(page.GetByTestId("activities-view-week")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(page.GetByTestId("activity-week-row")).ToHaveCountAsync(2);
        await Expect(ActivityPages.Row(page, "Run").Locator(".tw-sq.today")).ToHaveAttributeAsync("data-state", "Done");
        await TrackerJourneyTests.AssertFitsAsync(page);

        // A swipe to the right (a mouse drag here) brings the list: blocks, then "Add".
        await page.Mouse.MoveAsync(40, 600);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(280, 605, new() { Steps = 8 });
        await page.Mouse.UpAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=list$"));
        var names = page.GetByTestId("activity-block").Locator(".tb-name");
        await Expect(names).ToHaveTextAsync(["Run", "Reading a long book in the evening"]);
        await Expect(page.GetByTestId("activity-block").First.GetByTestId("activity-block-done")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("activity-block-add")).ToBeVisibleAsync();
        await TrackerJourneyTests.AssertFitsAsync(page);

        // The grip drags the book above Run, once the list has slid in; the week follows, after a reload too.
        await page.WaitForFunctionAsync("() => document.getAnimations().length === 0");
        var grips = page.GetByTestId("activity-block-grip");
        var from = (await grips.Nth(1).BoundingBoxAsync())!;
        var to = (await grips.Nth(0).BoundingBoxAsync())!;
        var x = from.X + (from.Width / 2);
        await page.Mouse.MoveAsync(x, from.Y + (from.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, to.Y + 2, new() { Steps = 10 });
        await page.Mouse.UpAsync();
        await Expect(names).ToHaveTextAsync(["Reading a long book in the evening", "Run"]);
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=list$")); // a drag is not a swipe
        await page.ReloadAsync();
        await Expect(names).ToHaveTextAsync(["Reading a long book in the evening", "Run"]);

        // A long press opens the editor, which comes back to the list.
        await TrackerJourneyTests.LongPressAsync(page.GetByTestId("activity-block").Last);
        await Expect(page.GetByTestId("activity-name")).ToHaveValueAsync("Run");
        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=list$"));

        // The stats: the first activity's heatmap, then its card; the options behind the settings icon.
        await page.GetByTestId("activities-view-stats").ClickAsync();
        await TrackerJourneyTests.UseWideFontAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Run", Exact = true }).ClickAsync();
        await Expect(page.GetByTestId("heatmap-panel").Locator("h2")).ToHaveTextAsync("Run");
        await Expect(page.GetByTestId("activity-stats-week")).ToContainTextAsync("1");
        await Expect(page.GetByTestId("stat-current-streak")).ToHaveTextAsync("1");
        await page.GetByTestId("heatmap-settings").ClickAsync();
        await Expect(page.GetByTestId("heatmap-options")).ToBeVisibleAsync();
        await TrackerJourneyTests.AssertFitsAsync(page);

        // The dark theme: other colors, the same layout.
        var block = page.GetByTestId("activity-stats");
        var light = await block.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        Assert.NotEqual(light, await block.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
        await TrackerJourneyTests.AssertFitsAsync(page);

        // The Calendar keeps Week and Month; an old heatmap link opens these stats.
        await page.GetByRole(AriaRole.Link, new() { Name = "Calendar" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Heatmap" })).ToHaveCountAsync(0);
        await page.GotoAsync(app.BaseUrl + "calendar?view=heatmap&activity=tasks");
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=stats&activity=tasks$"));
        await Expect(page.GetByTestId("task-heatmap-panel")).ToBeVisibleAsync();
    }
}
