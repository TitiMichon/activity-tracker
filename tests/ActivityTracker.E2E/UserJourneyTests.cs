using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>End-to-end scenarios in a real browser against the published app.</summary>
[Collection(E2ECollection.Name)]
public class UserJourneyTests(AppFixture app)
{
    /// <summary>
    /// Clicks "Log {name}" on Today: in the day list when the activity is planned today (depends on the real date), where a
    /// quantity's + logs its step (#132), otherwise in the folded "More for today" section, where a quantity opens its panel
    /// and, with <paramref name="add"/>, its step is added from there.
    /// </summary>
    internal static async Task LogOnTodayAsync(IPage page, string name, bool add = true)
    {
        // Role queries skip hidden elements, such as the content of a closed <details>.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Log {name}", Exact = true, IncludeHidden = true }).First).ToBeAttachedAsync();
        var visible = page.GetByRole(AriaRole.Button, new() { Name = $"Log {name}", Exact = true });
        if (await visible.CountAsync() == 0)
        {
            await OpenMoreForTodayAsync(page);
        }

        await visible.First.ClickAsync();
        var inDayList = await page.GetByTestId("day-list").GetByRole(AriaRole.Button, new() { Name = $"Log {name}", Exact = true }).CountAsync() > 0;
        if (add && !inDayList)
        {
            await page.GetByTestId("more-today").GetByTestId("qa-add").ClickAsync();
        }
    }

    private static async Task OpenMoreForTodayAsync(IPage page)
    {
        var more = page.GetByTestId("more-today");
        if (await more.GetAttributeAsync("open") is null)
        {
            await more.Locator("summary").ClickAsync();
        }
    }

    [E2EFact]
    public async Task App_starts_on_today_with_the_mood_tracker_and_no_activities()
    {
        var page = await app.NewPageAsync();

        await Expect(page.GetByTestId("today-title")).ToHaveTextAsync(DateTime.Today.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture));
        await Expect(page.GetByTestId("tracker").Locator(".tracker-circle")).ToHaveAttributeAsync("aria-label", "Mood: nothing yet");
        await Expect(page.GetByText("No activities yet.")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task Settings_shows_semantic_version()
    {
        var page = await app.NewPageAsync("settings");

        await Expect(page.GetByTestId("app-version")).ToHaveTextAsync(new Regex(@"^Activity Tracker v\d+\.\d+\.\d+"));
    }

    [E2EFact]
    public async Task A_logged_activity_persists_and_shows_on_calendar_and_heatmap()
    {
        var page = await app.NewPageAsync();
        await ActivityPages.AddAsync(page, app.BaseUrl, "Sport");

        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await LogOnTodayAsync(page, "Sport");
        await Expect(page.Locator(".toast")).ToContainTextAsync("Sport");
        await Expect(page.GetByTestId("entry-list")).ToContainTextAsync("Sport");

        // Data survives a reload (localStorage).
        await page.ReloadAsync();
        await Expect(page.GetByTestId("entry-list")).ToContainTextAsync("Sport");

        await page.GetByRole(AriaRole.Link, new() { Name = "Calendar" }).ClickAsync();
        await Expect(page.Locator(".month-day.today .badge:not(.faded)")).ToHaveCountAsync(1);

        // The heatmaps are in the Activities tab (#119, #125), the numbers in its Stats.
        await page.GetByRole(AriaRole.Link, new() { Name = "Activities" }).ClickAsync();
        await page.GetByTestId("activities-view-stats").ClickAsync();
        await Expect(page.Locator(".hm-cell.today")).ToHaveAttributeAsync("data-level", "1"); // one step of 30 min
        await page.GetByTestId("insights-stats").ClickAsync();
        await Expect(page.GetByTestId("activity-stats-lifetime")).ToContainTextAsync("1");
    }

    [E2EFact]
    public async Task Create_custom_quantity_activity_and_log_a_value()
    {
        var page = await app.NewPageAsync("activities/new");

        await page.GetByTestId("activity-name").FillAsync("Guitar");
        await page.GetByTestId("activity-unit").FillAsync("min");
        await page.GetByRole(AriaRole.Button, new() { Name = "Icon 🎸" }).ClickAsync();
        await page.GetByTestId("activity-has-goal").CheckAsync();
        await page.GetByTestId("goal-target").FillAsync("120");
        await page.GetByTestId("activity-save").ClickAsync();

        await Expect(ActivityPages.Row(page, "Guitar")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await LogOnTodayAsync(page, "Guitar", add: false);
        await page.GetByLabel("Value").FillAsync("25");
        await page.GetByTestId("qa-add").ClickAsync();

        await Expect(page.GetByTestId("entry-list")).ToContainTextAsync("25 min");
        await Expect(page.GetByTestId("goal")).ToContainTextAsync("25 / 120");
    }

    /// <summary>
    /// A quantity on Today's list (#132), on a 320px phone with wide fonts, light and dark: + adds its step, then
    /// "− total +" shows; a tap on the total sets an exact value; − takes a step off, then removes the entry.
    /// </summary>
    [E2EFact]
    public async Task Plus_and_minus_steps_on_today_fit_a_small_phone()
    {
        var page = await app.NewPageAsync("activities/new");
        await page.SetViewportSizeAsync(320, 780);
        await page.GetByTestId("activity-name").FillAsync("Guitar practice in the evening");
        await page.GetByTestId("activity-frequency").SelectOptionAsync("Daily");
        await page.GetByTestId("activity-times-per-day").FillAsync("2"); // the longest row: progress, reminder and steps
        await page.GetByTestId("activity-has-reminder").CheckAsync();
        await page.GetByTestId("activity-reminder-time").FillAsync("23:59");
        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(ActivityPages.Row(page, "Guitar practice")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await TrackerJourneyTests.UseWideFontAsync(page);
        var row = page.GetByTestId("day-activity").Filter(new() { HasText = "Guitar practice" });
        var plus = row.GetByRole(AriaRole.Button, new() { Name = "Log Guitar practice in the evening" });
        var total = row.GetByTestId("step-total");
        await Expect(row.GetByTestId("step-down")).ToHaveCountAsync(0);
        await TrackerJourneyTests.AssertFitsAsync(page);

        await plus.ClickAsync();
        await Expect(total).ToHaveTextAsync("30 min");
        await Expect(row.GetByTestId("activity-detail")).ToHaveTextAsync("1 / 2");
        await TrackerJourneyTests.AssertFitsAsync(page);
        await plus.ClickAsync();
        await plus.ClickAsync();
        await Expect(total).ToHaveTextAsync("90 min");
        await Expect(row.GetByTestId("activity-detail")).ToHaveTextAsync("Done ✓");

        // The dark theme: other colors, the same layout.
        var light = await total.EvaluateAsync<string>("e => getComputedStyle(e).color");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        Assert.NotEqual(light, await total.EvaluateAsync<string>("e => getComputedStyle(e).color"));
        await TrackerJourneyTests.AssertFitsAsync(page);

        var minus = row.GetByRole(AriaRole.Button, new() { Name = "Remove 30 min of Guitar practice in the evening" });
        await minus.ClickAsync();
        await Expect(total).ToHaveTextAsync("60 min");

        // An exact value: the total opens the last entry (the second session, 30 min).
        await total.ClickAsync();
        var editor = page.GetByTestId("entry-editor");
        await editor.GetByRole(AriaRole.Spinbutton).FillAsync("45");
        await editor.GetByTestId("entry-save").ClickAsync();
        await Expect(total).ToHaveTextAsync("75 min");

        await minus.ClickAsync(); // 45 → 15
        await Expect(total).ToHaveTextAsync("45 min");
        await minus.ClickAsync(); // the second entry goes
        await minus.ClickAsync(); // then the first
        await Expect(total).ToHaveCountAsync(0);
        await Expect(row.GetByTestId("step-down")).ToHaveCountAsync(0);

        await page.ReloadAsync();
        await Expect(page.GetByTestId("day-activity").Filter(new() { HasText = "Guitar practice" }).GetByTestId("step-total")).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task Mood_entry_colors_the_heatmap_with_option_color()
    {
        // A new app has the Mood tracker: five taps on its circle, Awful → … → Great, colored without an emoji.
        var page = await app.NewPageAsync();
        var circle = page.GetByTestId("tracker").Locator(".tracker-circle");
        for (var i = 0; i < 5; i++)
        {
            await circle.ClickAsync();
        }

        await Expect(circle).ToHaveAttributeAsync("aria-label", "Mood: Great");
        await Expect(circle).ToHaveAttributeAsync("style", new Regex("#facc15"));
        await Expect(circle.Locator(".tracker-icon")).ToHaveCountAsync(0);

        // Trackers have their heatmap in the Track tab (#100), not in the Activities tab's.
        await page.GotoAsync(app.BaseUrl + "activities?view=stats");
        await Expect(page.GetByTestId("insights")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("heatmap-panel")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Link, new() { Name = "Track", Exact = true }).ClickAsync();
        await page.GetByTestId("track-view-stats").ClickAsync();
        await Expect(page.GetByTestId("tracker-stats-month").Locator(".hm-cell.today")).ToHaveAttributeAsync("style", new Regex("#facc15"));
    }

    [E2EFact]
    public async Task Repeated_hidden_activity_with_reminder()
    {
        var page = await app.NewPageAsync("activities/new");

        await page.GetByTestId("activity-name").FillAsync("Water");
        await page.GetByTestId("activity-frequency").SelectOptionAsync("Daily");
        await page.GetByTestId("activity-times-per-day").FillAsync("3");
        await page.GetByTestId("activity-show-calendar").UncheckAsync();
        await page.GetByTestId("activity-has-reminder").CheckAsync();
        await page.GetByTestId("activity-reminder-time").FillAsync("00:00");
        await page.GetByTestId("activity-save").ClickAsync();

        // The reminder time has passed and nothing is logged: the reminder shows right away.
        await Expect(page.Locator(".toast")).ToContainTextAsync("Water: 0 / 3 today");

        // Planned daily: it is a row of today's list, each + counts (a step of 30 min, the default).
        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        var row = page.GetByTestId("day-activity").Filter(new() { HasText = "Water" });
        var log = row.GetByRole(AriaRole.Button, new() { Name = "Log Water" });
        await log.ClickAsync();
        await Expect(row.GetByTestId("activity-detail")).ToHaveTextAsync("1 / 3");
        await log.ClickAsync();
        await log.ClickAsync();
        await Expect(row).ToContainTextAsync("Done ✓");
        await Expect(row.GetByTestId("step-total")).ToHaveTextAsync("90 min");
        await Expect(page.GetByTestId("day-summary")).ToHaveTextAsync("1 / 1 done");

        // Nothing is left on today: Water is hidden, and the Mood tracker is not "planned" (#101).
        await page.GetByRole(AriaRole.Link, new() { Name = "Calendar" }).ClickAsync();
        await Expect(page.Locator(".month-day.today .badge:not(.faded)")).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task Editing_an_entry_time_keeps_the_typed_time()
    {
        // Regression for #9: in the browser, time fields snapped back to their previous value.
        var page = await app.NewPageAsync();
        await ActivityPages.AddAsync(page, app.BaseUrl, "Sport");
        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await LogOnTodayAsync(page, "Sport");

        await OpenMoreForTodayAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Edit Sport entry" }).ClickAsync();
        await page.GetByTestId("entry-editor").GetByLabel("Time").FillAsync("00:05");
        await page.GetByTestId("entry-save").ClickAsync();

        await Expect(page.GetByTestId("entry-list")).ToContainTextAsync("00:05");
    }

    [E2EFact]
    public async Task Tasks_added_on_today_are_ticked_and_kept_after_a_reload()
    {
        var page = await app.NewPageAsync();
        var input = page.GetByTestId("day-add-input");

        await input.FillAsync("Groceries");
        await input.PressAsync("Enter");
        await input.FillAsync("Get a present");
        await input.PressAsync("Enter");

        await Expect(page.GetByTestId("day-task")).ToHaveCountAsync(2);
        await Expect(input).ToHaveValueAsync("");
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Groceries" }).CheckAsync();
        await Expect(page.GetByTestId("day-summary")).ToHaveTextAsync("1 / 2 done");

        await page.ReloadAsync();
        await Expect(page.GetByTestId("day-task").First).ToContainTextAsync("Get a present");
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Groceries" })).ToBeCheckedAsync();

        // Delete, then undo.
        await page.GetByRole(AriaRole.Button, new() { Name = "Get a present" }).ClickAsync();
        await page.GetByTestId("task-delete").ClickAsync();
        await Expect(page.GetByTestId("day-task")).ToHaveCountAsync(1);
        await page.Locator(".toast").GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Expect(page.GetByTestId("day-task")).ToHaveCountAsync(2);
    }

    [E2EFact]
    public async Task Grocery_list_is_ticked_step_by_step_and_reused()
    {
        var page = await app.NewPageAsync();
        var input = page.GetByTestId("day-add-input");
        await input.FillAsync("Groceries");
        await input.PressAsync("Enter");

        await page.GetByTestId("day-task").GetByRole(AriaRole.Button, new() { Name = "Groceries" }).ClickAsync();
        var step = page.GetByTestId("subtask-add-input");
        foreach (var item in new[] { "Milk", "Bread" })
        {
            await step.FillAsync(item);
            await step.PressAsync("Enter");
        }

        await Expect(page.GetByTestId("subtask-progress")).ToHaveTextAsync("0/2");
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Milk" }).CheckAsync();
        await Expect(page.GetByTestId("subtask-progress")).ToHaveTextAsync("1/2");
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Bread" }).CheckAsync();
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Groceries" })).ToBeCheckedAsync();

        // Next week: the same list again.
        await page.ReloadAsync();
        await Expect(page.GetByTestId("subtask-progress")).ToHaveTextAsync("2/2");
        await page.GetByTestId("day-task").GetByRole(AriaRole.Button, new() { Name = "Groceries" }).ClickAsync();
        await page.GetByTestId("subtask-untick-all").ClickAsync();
        await Expect(page.GetByTestId("subtask-progress")).ToHaveTextAsync("0/2");
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Groceries" })).Not.ToBeCheckedAsync();
    }

    [E2EFact]
    public async Task Todo_lists_backlog_swipe_and_a_list_item_shown_in_today()
    {
        var page = await app.NewPageAsync();

        // The Todo tab (#129): Today and Backlog first, as cards.
        await page.GetByRole(AriaRole.Link, new() { Name = "Todo" }).ClickAsync();
        await Expect(page.GetByTestId("todo-card")).ToHaveCountAsync(2);
        await page.Locator("[data-testid=todo-card][data-list=backlog]").ClickAsync();
        await Expect(page.GetByTestId("todo-view-name")).ToHaveTextAsync("Backlog");
        var input = page.GetByTestId("todo-add-input");
        await input.FillAsync("Repair the car");
        await input.PressAsync("Enter");
        await Expect(page.GetByTestId("list-item")).ToHaveCountAsync(1);

        // A side swipe sends it to Today.
        var row = page.GetByTestId("list-item").First;
        var box = (await row.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 40, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + 90, box.Y + box.Height / 2, new() { Steps = 4 });
        await page.Mouse.MoveAsync(box.X + 220, box.Y + box.Height / 2, new() { Steps = 6 });
        await page.Mouse.UpAsync();
        await Expect(page.GetByTestId("list-item")).ToHaveCountAsync(0);
        await page.GetByTestId("todo-view-prev").ClickAsync();
        await Expect(page.GetByTestId("todo-view-name")).ToHaveTextAsync("Today");
        await Expect(page.GetByTestId("list-item")).ToContainTextAsync("Repair the car");

        // A list of my own, with an item also shown in Today: checking it there checks it in the list.
        await page.GetByRole(AriaRole.Link, new() { Name = "Todo" }).ClickAsync();
        await page.GetByTestId("todo-new").ClickAsync();
        await page.GetByTestId("todo-new-name").FillAsync("Holiday");
        await page.GetByTestId("todo-new-name").PressAsync("Enter");
        await Expect(page.GetByTestId("todo-view-name")).ToHaveTextAsync("Holiday");
        await page.GetByTestId("todo-add-input").FillAsync("Passport");
        await page.GetByTestId("todo-add-input").PressAsync("Enter");
        await page.GetByTestId("list-item").ClickAsync(new() { Button = MouseButton.Right }); // a long press on a phone
        await page.GetByTestId("todo-menu-view-today").ClickAsync();
        await page.GetByTestId("todo-menu-close").ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Passport" }).CheckAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Todo" }).ClickAsync();
        await Expect(page.Locator("[data-testid=todo-card]", new() { HasText = "Holiday" }).GetByTestId("todo-card-count")).ToHaveTextAsync("1/1");

        // Locked: still checkable, nothing to add.
        await page.Locator("[data-testid=todo-card]", new() { HasText = "Holiday" }).ClickAsync();
        await page.GetByTestId("todo-settings-open").ClickAsync();
        await page.GetByTestId("todo-lock").CheckAsync();
        await page.GetByTestId("todo-settings-close").ClickAsync();
        await Expect(page.GetByTestId("todo-add-input")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Passport" }).UncheckAsync();
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Done: Passport" })).Not.ToBeCheckedAsync();
    }

    [E2EFact]
    public async Task Tracker_is_added_from_today_tapped_and_corrected_with_the_menu()
    {
        var page = await app.NewPageAsync();

        await page.GetByTestId("tracker-add").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/track/new"));
        await page.GetByTestId("tracker-name").FillAsync("Stretch");
        await page.GetByTestId("tracker-form").Locator("button[type=submit]").ClickAsync();

        // A check tracker (the default kind): a tap checks it, the next one unchecks it.
        var stretch = page.GetByTestId("tracker").Filter(new() { HasText = "Stretch" });
        var circle = stretch.Locator(".tracker-circle");
        await Expect(circle).ToHaveAttributeAsync("aria-label", "Stretch: nothing yet");
        await circle.ClickAsync();
        await Expect(circle).ToHaveAttributeAsync("aria-label", "Stretch: done");
        await Expect(circle.GetByTestId("tracker-check-mark")).ToBeVisibleAsync();
        await circle.ClickAsync();
        await Expect(circle).ToHaveAttributeAsync("aria-label", "Stretch: nothing yet");
        await circle.ClickAsync();

        await circle.ClickAsync(new() { Button = MouseButton.Right }); // a long press on phones
        await page.GetByTestId("tracker-plus").ClickAsync(); // stays checked
        await Expect(circle).ToHaveAttributeAsync("aria-label", "Stretch: done");
        await page.ReloadAsync();
        await Expect(stretch.Locator(".tracker-circle")).ToHaveAttributeAsync("aria-label", "Stretch: done");

        await stretch.Locator(".tracker-circle").ClickAsync(new() { Button = MouseButton.Right });
        await page.GetByTestId("tracker-minus").ClickAsync();
        await Expect(stretch.Locator(".tracker-circle")).ToHaveAttributeAsync("aria-label", "Stretch: nothing yet");
    }

    [E2EFact]
    public async Task Deep_link_to_week_view_works()
    {
        var page = await app.NewPageAsync("calendar?view=week&date=2026-01-07");

        await Expect(page.GetByTestId("week-view")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("calendar-title")).ToHaveTextAsync("5 – 11 Jan 2026");
    }
}
