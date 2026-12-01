using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Trackers on the calendar (#101), on a phone: the background tracker tints the day it has a value.</summary>
[Collection(E2ECollection.Name)]
public class CalendarTrackerJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task The_background_tracker_tints_today_in_the_month_and_the_week()
    {
        var page = await app.NewPageAsync("track/new");
        await page.SetViewportSizeAsync(320, 780);

        await page.GetByTestId("tracker-name").FillAsync("Energy");
        await page.GetByTestId("tracker-kind-Scale").ClickAsync();
        await page.GetByTestId("tracker-advanced").Locator("summary").ClickAsync();
        await page.GetByTestId("tracker-calendar-background").CheckAsync();
        await page.GetByTestId("tracker-save").ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await page.GetByTestId("tracker").Filter(new() { HasText = "Energy" }).Locator(".tracker-circle").ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Calendar" }).ClickAsync();
        var today = page.Locator(".month-day.today");
        await Expect(today).ToHaveClassAsync(new Regex(@"\btinted\b"));
        await Expect(today).ToHaveAttributeAsync("style", new Regex("--day-c:#[0-9a-fA-F]{6}"));
        await Expect(today).ToHaveAttributeAsync("aria-label", new Regex("Energy"));
        await Expect(page.Locator(".month-day.tinted")).ToHaveCountAsync(1);
        await TrackerJourneyTests.AssertFitsAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Week", Exact = true }).ClickAsync();
        await Expect(page.Locator(".week-col.today")).ToHaveClassAsync(new Regex(@"\btinted\b"));
        await TrackerJourneyTests.AssertFitsAsync(page);
    }
}
