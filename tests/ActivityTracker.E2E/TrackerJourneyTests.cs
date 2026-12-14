using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// Trackers as their own category (#95) on a phone: edited from the Track tab (a long press on a block, #98), paused
/// instead of archived (#110), and old links to the activity editor still open them.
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
    public async Task A_paused_tracker_leaves_today_and_is_faded_at_the_end_of_the_trackers()
    {
        var page = await app.NewPageAsync("activities?view=trackers");
        await page.SetViewportSizeAsync(320, 780);

        await LongPressAsync(page.GetByTestId("tracker-block").Filter(new() { HasText = "Mood" }));
        await Expect(page).ToHaveURLAsync(new Regex(@"/track/[0-9a-f-]{36}\?from=blocks$"));
        var moodUrl = page.Url;
        await AssertFitsAsync(page);
        await page.GetByTestId("tracker-advanced").Locator("summary").ClickAsync();
        await UseWideFontAsync(page);
        await AssertFitsAsync(page); // the switches and their labels
        await Expect(page.GetByTestId("tracker-paused")).Not.ToBeCheckedAsync(); // off by default
        await page.GetByTestId("tracker-paused").CheckAsync();
        await page.GetByTestId("tracker-save").ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=trackers$")); // back to the blocks
        await Expect(page.GetByTestId("tracker-block-inactive")).ToContainTextAsync("Mood");
        await Expect(page.GetByTestId("tracker-block-inactive")).ToHaveClassAsync(new Regex(@"\binactive\b"));
        await Expect(page.GetByTestId("tracker-block")).ToHaveCountAsync(0);
        await AssertFitsAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Today", Exact = true }).ClickAsync();
        await Expect(page.GetByTestId("tracker")).ToHaveCountAsync(0);

        // A bookmark of the activity editor from before still opens the tracker.
        await page.GotoAsync(moodUrl.Replace("/track/", "/activities/"));
        await Expect(page).ToHaveURLAsync(moodUrl);
        await page.GetByTestId("tracker-advanced").Locator("summary").ClickAsync();
        await Expect(page.GetByTestId("tracker-paused")).ToBeCheckedAsync();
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
        await Expect(page.GetByTestId("tracker-goal-mode")).ToHaveAttributeAsync("aria-pressed", "true");
        await page.GetByTestId("tracker-amount").FillAsync("2");
        await Expect(page.GetByTestId("tracker-paused")).ToBeHiddenAsync(); // folded under Advanced
        await AssertFitsAsync(page);
        await page.GetByTestId("tracker-save").ClickAsync();

        var circle = page.GetByTestId("tracker").Filter(new() { HasText = "Water" }).Locator(".tracker-circle");
        await circle.ClickAsync();
        await circle.ClickAsync();
        await Expect(circle).ToHaveAttributeAsync("aria-label", "Water: 2 of 2, reached");
        await Expect(circle.GetByTestId("tracker-goal-mark")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task Scale_levels_have_names_and_reset_to_the_mood_scale_after_a_confirmation()
    {
        var page = await app.NewPageAsync("track/new");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);

        await page.GetByTestId("tracker-name").FillAsync("Energy");
        await page.GetByTestId("tracker-kind-Scale").ClickAsync();
        await Expect(page.GetByTestId("tracker-level")).ToHaveCountAsync(5);
        await Expect(page.GetByTestId("tracker-level-name").First).ToHaveValueAsync("Awful");
        await AssertFitsAsync(page);
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Level 3 name" }).FillAsync("Fine");
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove level 5" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Reset" }).ClickAsync();
        await Expect(page.GetByTestId("tracker-level")).ToHaveCountAsync(4);
        await page.GetByRole(AriaRole.Button, new() { Name = "Replace the levels?" }).ClickAsync();
        await Expect(page.GetByTestId("tracker-level")).ToHaveCountAsync(5);
        await Expect(page.GetByTestId("tracker-level-name").Nth(2)).ToHaveValueAsync("Okay");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Level 3 name" }).FillAsync("Fine");
        await page.GetByTestId("tracker-save").ClickAsync();
        await Expect(page.GetByTestId("tracker-week")).ToContainTextAsync("Energy");
    }

    [E2EFact]
    public async Task The_color_wheel_picks_a_color_by_tap_and_drag_and_fits_a_small_phone()
    {
        var page = await app.NewPageAsync("track/new");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);

        var swatch = page.GetByTestId("tracker-color");
        var before = await swatch.GetAttributeAsync("style");
        await swatch.ClickAsync();
        var disc = page.GetByTestId("color-wheel-disc");
        await Expect(disc).ToBeVisibleAsync();
        await AssertFitsAsync(page);

        // A tap at the top of the disc: red.
        var box = (await disc.BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(box.X + (box.Width / 2), box.Y + 2);
        await Expect(swatch).ToHaveAttributeAsync("style", new Regex("^--c:#(?!" + before![4..] + ")[0-9a-f]{6}$"));
        var red = await swatch.GetAttributeAsync("style");

        // A drag to the left: blue-violet.
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + 4);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + (box.Width / 2) - 20, box.Y + 10, new() { Steps = 3 });
        await page.Mouse.MoveAsync(box.X + 2, box.Y + (box.Height / 2), new() { Steps = 3 });
        await page.Mouse.UpAsync();
        await Expect(swatch).Not.ToHaveAttributeAsync("style", red!);

        // The bar, at the bottom: black.
        var bar = (await page.GetByTestId("color-wheel-bar").BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(bar.X + (bar.Width / 2), bar.Y + bar.Height - 0.5f);
        await Expect(swatch).ToHaveAttributeAsync("style", new Regex("^--c:#0[0-9a-f]0[0-9a-f]0[0-9a-f]$")); // all but black

        await page.GetByTestId("color-wheel-close").ClickAsync(new() { Position = new() { X = 5, Y = 5 } });
        await Expect(page.GetByTestId("color-wheel")).ToHaveCountAsync(0);
        await page.GetByTestId("tracker-name").FillAsync("Night");
        await page.GetByTestId("tracker-save").ClickAsync();
        await Expect(page.GetByTestId("tracker-week")).ToContainTextAsync("Night");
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
        await page.GetByTestId("tracker-amount").FillAsync("2");
        await page.GetByTestId("tracker-save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=trackers$")); // the trackers' panel (#339)
        await UseWideFontAsync(page);

        var water = page.GetByTestId("tracker-block").Filter(new() { HasText = "Water" });
        await water.GetByTestId("tracker-block-plus").ClickAsync();
        await water.GetByTestId("tracker-block-plus").ClickAsync();
        await Expect(water.GetByTestId("tracker-block-value")).ToHaveTextAsync("2/2");
        await Expect(water.GetByTestId("tracker-block-met")).ToBeVisibleAsync();
        await AssertFitsAsync(page);

        // Logged from Track, it shows on Today too.
        await page.GetByRole(AriaRole.Link, new() { Name = "Today", Exact = true }).ClickAsync();
        await Expect(page.GetByTestId("tracker").Filter(new() { HasText = "Water" }).Locator(".tracker-circle")).ToHaveAttributeAsync("aria-label", new Regex("^Water with a long name: 2 of 2"));
    }

    [E2EFact]
    public async Task The_week_view_shows_each_tracker_day_and_fits_a_small_phone()
    {
        var page = await app.NewPageAsync("activities?view=trackers");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);
        await page.GetByTestId("tracker-block").Filter(new() { HasText = "Mood" }).GetByTestId("tracker-block-right").ClickAsync();

        await Expect(page.GetByTestId("tracker-week")).ToBeVisibleAsync(); // above the blocks (#344)

        var mood = page.GetByTestId("tracker-week-row").Filter(new() { HasText = "Mood" });
        await Expect(mood.GetByTestId("tracker-week-day")).ToHaveCountAsync(7);
        await Expect(mood.Locator("[data-state=Level].today")).ToHaveCountAsync(1);
        await AssertFitsAsync(page);

        await page.GetByTestId("tracker-week-prev").ClickAsync();
        await Expect(mood.Locator("[data-state=Level]")).ToHaveCountAsync(0);
        await AssertFitsAsync(page);

        await Expect(page.GetByTestId("tracker-blocks")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task The_stats_view_shows_a_heatmap_and_stats_and_fits_a_small_phone()
    {
        var page = await app.NewPageAsync("activities?view=trackers");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);
        await page.GetByTestId("tracker-block").Filter(new() { HasText = "Mood" }).GetByTestId("tracker-block-right").ClickAsync();

        await TrackerStatsAsync(page);
        await Expect(page.GetByTestId("tracker-stats-month").Locator(".hm-cell.today")).ToHaveAttributeAsync("data-level", "4");
        // Under the heatmap, in its own card: the podium of the levels (a single one logged: a single place).
        var place = page.GetByTestId("tracker-podium-place");
        await Expect(place).ToHaveCountAsync(1);
        await Expect(place).ToHaveAttributeAsync("data-place", "1");
        await Expect(place.Locator(".ts-bar")).ToHaveTextAsync("1");
        Assert.True(await page.EvaluateAsync<bool>(@"() => {
            const [map, stats] = document.querySelectorAll('section.card');
            return map.dataset.testid === 'tracker-stats' && stats.dataset.testid === 'tracker-stats-summary'
                && stats.getBoundingClientRect().top >= map.getBoundingClientRect().bottom;
        }"));
        await AssertFitsAsync(page);
        await Expect(page.GetByTestId("tracker-stats-mode-weeks")).ToHaveCountAsync(0); // the month or the year only (#131)

        await page.GetByTestId("tracker-stats-mode-year").ClickAsync();
        await Expect(page.GetByTestId("heatmap")).ToBeVisibleAsync();
        await Expect(place).ToHaveCountAsync(1); // the year's podium
        await AssertFitsAsync(page);
    }

    private static string DaysAgo(int days) => DateOnly.FromDateTime(DateTime.Today).AddDays(-days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    [E2EFact]
    public async Task A_past_day_is_edited_from_the_week_and_from_the_heatmap_on_a_small_phone()
    {
        var page = await app.NewPageAsync("activities?view=trackers");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);

        // The week: yesterday's square (last week's, on the week's first day) opens its editor; a level colors it.
        var mood = page.GetByTestId("tracker-week-row").Filter(new() { HasText = "Mood" });
        await Expect(mood.GetByTestId("tracker-week-day")).ToHaveCountAsync(7);
        var yesterday = mood.Locator($"[data-date='{DaysAgo(1)}']");
        if (await yesterday.CountAsync() == 0)
        {
            await page.GetByTestId("tracker-week-prev").ClickAsync();
        }

        await Expect(yesterday).ToHaveAttributeAsync("data-state", "Empty");
        await yesterday.ClickAsync();
        var editor = page.GetByTestId("tracker-day-editor");
        await Expect(editor).ToHaveAttributeAsync("data-date", DaysAgo(1));
        await AssertFitsAsync(page);
        await editor.GetByTestId("tracker-day-level").Nth(2).ClickAsync();
        await Expect(editor.GetByTestId("tracker-day-level").Nth(2)).ToHaveAttributeAsync("aria-pressed", "true");
        await editor.GetByTestId("tracker-day-close").ClickAsync();
        await Expect(editor).ToHaveCountAsync(0);
        await Expect(yesterday).ToHaveAttributeAsync("data-state", "Level");

        // The heatmap: two days ago (last month's, early in a month), then its stats follow.
        await TrackerStatsAsync(page);
        var cell = page.GetByTestId("tracker-stats-month").Locator($"[data-date='{DaysAgo(2)}']");
        await Expect(page.GetByTestId("tracker-stats-month")).ToBeVisibleAsync();
        if (await cell.CountAsync() == 0)
        {
            await page.GetByTestId("tracker-stats-prev").ClickAsync();
        }

        await Expect(cell).ToHaveAttributeAsync("data-level", "0");
        await cell.ClickAsync();
        await Expect(editor).ToHaveAttributeAsync("data-date", DaysAgo(2));
        await AssertFitsAsync(page);
        await editor.GetByTestId("tracker-day-level").Nth(4).ClickAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(editor).ToHaveCountAsync(0);
        await Expect(cell).ToHaveAttributeAsync("data-level", "4");
        await Expect(page.GetByTestId("tracker-podium-place").First).ToBeVisibleAsync();
        await AssertFitsAsync(page);

        // Saved for that day, not today.
        await page.GotoAsync(app.BaseUrl + "activities?view=trackers");
        await Expect(page.GetByTestId("tracker-week-row").Filter(new() { HasText = "Mood" }).Locator(".today")).ToHaveAttributeAsync("data-state", "Empty");
    }

    /// <summary>A real finger (Chromium's touch input), as in the Android WebView.</summary>
    private static async Task<ICDPSession> TouchAsync(IPage page)
    {
        var cdp = await page.Context.NewCDPSessionAsync(page);
        await cdp.SendAsync("Emulation.setTouchEmulationEnabled", new() { ["enabled"] = true, ["maxTouchPoints"] = 1 });
        return cdp;
    }

    /// <summary>A finger pressed at (x1, y1), moved to (x2, y2) in a few steps, then lifted.</summary>
    private static async Task FingerAsync(ICDPSession cdp, float x1, float y1, float x2, float y2, int steps = 8)
    {
        Task Touch(string type, float x, float y) => cdp.SendAsync("Input.dispatchTouchEvent", new()
        {
            ["type"] = type,
            ["touchPoints"] = type == "touchEnd" ? Array.Empty<object>() : new object[] { new Dictionary<string, object> { ["x"] = x, ["y"] = y } },
        });

        await Touch("touchStart", x1, y1);
        for (var i = 1; i <= steps; i++)
        {
            await Touch("touchMove", x1 + ((x2 - x1) * i / steps), y1 + ((y2 - y1) * i / steps));
        }

        await Touch("touchEnd", x2, y2);
    }

    /// <summary>Waits for the view to finish sliding in (it comes from the side for a moment).</summary>
    private static Task SlidAsync(IPage page) => page.WaitForFunctionAsync("() => document.getAnimations().length === 0");

    [E2EFact]
    public async Task The_trackers_panel_swipes_to_the_activities_or_the_stats()
    {
        var page = await app.NewPageAsync("activities?view=trackers");
        await page.SetViewportSizeAsync(320, 780);
        await UseWideFontAsync(page);
        await Expect(page.GetByTestId("tracker-week")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("activities-view-trackers")).ToHaveAttributeAsync("aria-pressed", "true");
        await AssertFitsAsync(page);

        // A finger to the left: the stats; to the right twice: the trackers, then the activities; nothing beyond.
        var cdp = await TouchAsync(page);
        await FingerAsync(cdp, 260, 400, 60, 410);
        await Expect(page.GetByTestId("insights")).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=stats$"));
        await SlidAsync(page);
        await AssertFitsAsync(page);
        await FingerAsync(cdp, 60, 400, 260, 400);
        await Expect(page.GetByTestId("tracker-week")).ToBeVisibleAsync();
        await FingerAsync(cdp, 60, 400, 260, 400);
        await Expect(page.GetByTestId("activity-add")).ToBeVisibleAsync();
        await FingerAsync(cdp, 60, 400, 260, 400);
        await Expect(page).ToHaveURLAsync(new Regex("/activities$"));
        await SlidAsync(page);
        await AssertFitsAsync(page);

        // A mostly vertical move is a scroll, not a swipe.
        await FingerAsync(cdp, 200, 500, 120, 300);
        await Expect(page).ToHaveURLAsync(new Regex("/activities$"));

        // A mouse drag swipes too.
        await page.Mouse.MoveAsync(280, 600);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(40, 605, new() { Steps = 8 });
        await page.Mouse.UpAsync();
        await Expect(page.GetByTestId("tracker-week")).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=trackers$"));
    }

    /// <summary>The trackers' heatmap and stats (#339): in the stats of the Activities tab.</summary>
    private static async Task TrackerStatsAsync(IPage page)
    {
        await page.GetByTestId("activities-view-stats").ClickAsync();
        await page.GetByTestId("insights-trackers").ClickAsync();
    }

    [E2EFact]
    public async Task Trackers_are_reordered_by_dragging_their_grip_and_today_follows()
    {
        var page = await app.NewPageAsync("activities?view=trackers");
        await page.SetViewportSizeAsync(320, 780);
        foreach (var name in new[] { "Water", "Vitamins" })
        {
            await page.GetByTestId("tracker-block-add").ClickAsync();
            await page.GetByTestId("tracker-name").FillAsync(name);
            await page.GetByTestId("tracker-save").ClickAsync();
            await Expect(page.GetByTestId("tracker-blocks")).ToContainTextAsync(name);
        }

        await UseWideFontAsync(page);
        var names = page.GetByTestId("tracker-block").Locator(".tb-name");
        await Expect(names).ToHaveTextAsync(["Mood", "Water", "Vitamins"]);
        await AssertFitsAsync(page);

        // The mouse drags Vitamins by its grip above Mood.
        var grips = page.GetByTestId("tracker-block-grip");
        var from = (await grips.Nth(2).BoundingBoxAsync())!;
        var to = (await grips.Nth(0).BoundingBoxAsync())!;
        var x = from.X + (from.Width / 2);
        await page.Mouse.MoveAsync(x, from.Y + (from.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, to.Y + 2, new() { Steps = 10 });
        await page.Mouse.UpAsync();
        await Expect(names).ToHaveTextAsync(["Vitamins", "Mood", "Water"]);
        await Expect(page.GetByTestId("tracker-block").First).Not.ToHaveAttributeAsync("style", new Regex("transform"));

        // A finger drags it back to the bottom: no scroll, no editor, no swipe.
        from = (await grips.Nth(0).BoundingBoxAsync())!;
        to = (await grips.Nth(2).BoundingBoxAsync())!;
        var cdp = await TouchAsync(page);
        await FingerAsync(cdp, x, from.Y + (from.Height / 2), x, to.Y + to.Height - 2, steps: 12);
        await Expect(names).ToHaveTextAsync(["Mood", "Water", "Vitamins"]);
        await Expect(page).ToHaveURLAsync(new Regex(@"/activities\?view=trackers$"));
        await AssertFitsAsync(page);

        // Saved, and the order of Today.
        await page.ReloadAsync();
        await Expect(names).ToHaveTextAsync(["Mood", "Water", "Vitamins"]);
        await page.GetByRole(AriaRole.Link, new() { Name = "Today", Exact = true }).ClickAsync();
        await Expect(page.GetByTestId("tracker")).ToHaveCountAsync(3);
        await Expect(page.GetByTestId("tracker").Nth(1)).ToContainTextAsync("Water");
        await Expect(page.GetByTestId("tracker").Nth(2)).ToContainTextAsync("Vitamins");
    }
}
