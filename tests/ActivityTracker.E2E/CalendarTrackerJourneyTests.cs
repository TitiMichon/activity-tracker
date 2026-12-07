using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// Trackers on the calendar (#101), on a phone: the background tracker tints the month's day it has a value; the week has
/// no tint and only highlights today (#130).
/// </summary>
[Collection(E2ECollection.Name)]
public class CalendarTrackerJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task The_background_tracker_tints_today_in_the_month_not_the_week()
    {
        var page = await app.NewPageAsync("activities/new");
        await page.SetViewportSizeAsync(320, 780);

        // A daily activity, planned and not done today.
        await page.GetByTestId("activity-name").FillAsync("Read");
        await page.GetByTestId("activity-frequency").SelectOptionAsync("Daily");
        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(ActivityPages.Row(page, "Read")).ToBeVisibleAsync();

        await page.GotoAsync(app.BaseUrl + "track/new");

        await page.GetByTestId("tracker-name").FillAsync("Energy");
        await page.GetByTestId("tracker-kind-Scale").ClickAsync();
        await page.GetByTestId("tracker-advanced").Locator("summary").ClickAsync();
        await page.GetByTestId("tracker-calendar-background").CheckAsync();
        await page.GetByTestId("tracker-save").ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Today", Exact = true }).ClickAsync();
        await page.GetByTestId("tracker").Filter(new() { HasText = "Energy" }).Locator(".tracker-circle").ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Calendar" }).ClickAsync();
        var today = page.Locator(".month-day.today");
        await Expect(today).ToHaveClassAsync(new Regex(@"\btinted\b"));
        await Expect(today).ToHaveAttributeAsync("style", new Regex("--day-c:#[0-9a-fA-F]{6}"));
        await Expect(today).ToHaveAttributeAsync("aria-label", new Regex("Energy"));
        await Expect(page.Locator(".month-day.tinted")).ToHaveCountAsync(1);
        await TrackerJourneyTests.AssertFitsAsync(page);

        // The week has no tracker tint (#130): only today stands out, outlined and lightly tinted in the accent.
        await page.GetByRole(AriaRole.Button, new() { Name = "Week", Exact = true }).ClickAsync();
        var todayCol = page.Locator(".week-col.today");
        await Expect(todayCol).ToHaveAttributeAsync("aria-current", "date");
        await Expect(page.Locator(".week-col.tinted")).ToHaveCountAsync(0);
        await Expect(page.Locator(".week-col[style]")).ToHaveCountAsync(0);
        var otherCol = page.Locator(".week-col:not(.today)").First;
        Assert.NotEqual(await BackgroundAsync(otherCol), await BackgroundAsync(todayCol));
        Assert.Equal(await BackgroundAsync(otherCol), await BackgroundAsync(page.Locator(".week-col:not(.today)").Last));

        // A planned activity is at full opacity today, faded on the days after it (Read starts today).
        Assert.Equal("1", await OpacityAsync(todayCol.Locator(".week-item.planned").Filter(new() { HasText = "Read" })));
        var later = page.Locator(".week-col.today ~ .week-col .week-item.planned").Filter(new() { HasText = "Read" });
        if (await later.CountAsync() > 0)
        {
            Assert.Equal("0.5", await OpacityAsync(later.First));
        }

        await TrackerJourneyTests.AssertFitsAsync(page);
    }

    private static Task<string> BackgroundAsync(ILocator locator) =>
        locator.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");

    private static Task<string> OpacityAsync(ILocator locator) =>
        locator.EvaluateAsync<string>("e => getComputedStyle(e).opacity");

    /// <summary>
    /// The calendar rework (#115) on a phone: in the month a tap selects a day for the summary below and a long press opens
    /// the day panel; there an activity, a tracker and a note are logged, and the back button closes it. In the week, a tap
    /// opens the panel and the trackers are placeholders under the activities.
    /// </summary>
    [E2EFact]
    public async Task Month_tap_and_long_press_week_tap_and_the_day_panel()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);
        await ActivityPages.AddAsync(page, app.BaseUrl, "Sport");

        await page.GetByRole(AriaRole.Link, new() { Name = "Calendar" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Day", Exact = true })).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("calendar-current")).ToHaveTextAsync("This month");
        var today = page.Locator(".month-day.today");
        var summary = page.GetByTestId("cal-summary");
        await Expect(today).ToHaveClassAsync(new Regex(@"\bselected\b"));
        var todayDate = await today.GetAttributeAsync("data-date");
        await Expect(summary).ToHaveAttributeAsync("data-date", todayDate!);
        await TrackerJourneyTests.AssertFitsAsync(page);

        // A tap on another day selects it: its summary, no panel.
        var other = page.Locator(".month-day:not(.other):not(.today)").First;
        var otherDate = await other.GetAttributeAsync("data-date");
        await other.ClickAsync();
        await Expect(summary).ToHaveAttributeAsync("data-date", otherDate!);
        await Expect(other).ToHaveClassAsync(new Regex(@"\bselected\b"));
        await Expect(page.GetByTestId("day-panel")).ToHaveCountAsync(0);

        // A long press (a right click with a mouse) opens today's panel.
        await today.ClickAsync(new() { Button = MouseButton.Right });
        var panel = page.GetByTestId("day-panel");
        await Expect(panel).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("day=" + todayDate));
        await page.GetByTestId("day-panel-add").ClickAsync();
        await panel.GetByTestId("qa-tile").Filter(new() { HasText = "Sport" }).ClickAsync();
        await panel.GetByTestId("qa-add").ClickAsync(); // a quantity (#132): its step, from the panel
        await Expect(panel.GetByTestId("day-panel-activity")).ToContainTextAsync("Sport");
        var mood = panel.GetByTestId("day-panel-tracker").Filter(new() { HasText = "Mood" });
        await mood.GetByTestId("day-panel-tracker-right").ClickAsync();
        await Expect(mood.GetByTestId("day-panel-tracker-left")).ToBeEnabledAsync();
        await panel.GetByTestId("day-note").FillAsync("Concert");
        await TrackerJourneyTests.AssertFitsAsync(page);

        // The back button closes it, and the note is kept.
        await page.GoBackAsync();
        await Expect(panel).ToHaveCountAsync(0);
        await Expect(today.GetByTestId("calendar-note")).ToBeVisibleAsync();
        await Expect(today.GetByTestId("calendar-tracker-dot")).ToHaveCountAsync(1);
        await today.ClickAsync();
        await Expect(summary.GetByTestId("cal-summary-note")).ToContainTextAsync("Concert");
        await Expect(summary.GetByTestId("cal-summary-activity")).ToContainTextAsync("Sport");

        // The week: a tap opens the panel; trackers are placeholders under the activities.
        await page.GetByRole(AriaRole.Button, new() { Name = "Week", Exact = true }).ClickAsync();
        await Expect(page.GetByTestId("calendar-current")).ToHaveTextAsync("This week");
        var day = page.Locator("[data-testid=week-day].today");
        await Expect(day.Locator(".week-item")).ToContainTextAsync("Sport");
        await Expect(day.Locator(".week-trackers [data-testid=calendar-tracker]").First).ToHaveAttributeAsync("aria-label", new Regex("^Mood"));
        await Expect(day.GetByTestId("calendar-note")).ToBeVisibleAsync();
        await TrackerJourneyTests.AssertFitsAsync(page);

        await day.ClickAsync();
        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel.GetByTestId("day-note")).ToHaveValueAsync("Concert");
        await TrackerJourneyTests.AssertFitsAsync(page);
        await panel.GetByTestId("day-panel-close").ClickAsync();
        await Expect(panel).ToHaveCountAsync(0);
        await Expect(page).Not.ToHaveURLAsync(new Regex("day="));
        await Expect(page.GetByTestId("week-view")).ToBeVisibleAsync();
    }
}
