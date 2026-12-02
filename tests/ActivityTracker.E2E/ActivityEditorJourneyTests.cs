using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// The activity editor in the tracker editor's style (#120) on a 320px phone with wide fonts: the header, the type
/// panels, the schedule and every Advanced field fit without a sideways scroll, in the light and the dark theme.
/// </summary>
[Collection(E2ECollection.Name)]
public class ActivityEditorJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Every_field_fits_a_small_phone_and_is_saved()
    {
        var page = await app.NewPageAsync("activities/new");
        await page.SetViewportSizeAsync(320, 780);
        await TrackerJourneyTests.UseWideFontAsync(page);
        await TrackerJourneyTests.AssertFitsAsync(page);

        await page.GetByTestId("activity-icon").FillAsync("🎸");
        await page.GetByTestId("activity-name").FillAsync("Guitar practice with a rather long name");
        await page.GetByTestId("activity-kind-Scale").ClickAsync();
        await Expect(page.GetByTestId("activity-level")).ToHaveCountAsync(5);
        await TrackerJourneyTests.AssertFitsAsync(page);

        await page.GetByTestId("activity-kind-Quantity").ClickAsync();
        await page.GetByTestId("activity-unit").FillAsync("min");
        await page.GetByTestId("activity-default-value").FillAsync("30");

        await page.GetByTestId("activity-frequency").SelectOptionAsync("Weekly");
        var days = page.GetByRole(AriaRole.Group, new() { Name = "Days of week" });
        await days.GetByRole(AriaRole.Button, new() { Name = "Mo" }).ClickAsync();
        await days.GetByRole(AriaRole.Button, new() { Name = "We" }).ClickAsync();
        await page.GetByTestId("activity-times-per-day").FillAsync("2");
        await TrackerJourneyTests.AssertFitsAsync(page);

        await page.GetByTestId("activity-advanced").Locator("summary").ClickAsync();
        await page.GetByTestId("activity-has-goal").CheckAsync();
        await page.GetByTestId("goal-direction").SelectOptionAsync("AtMost");
        await page.GetByTestId("goal-target").FillAsync("300");
        await page.GetByTestId("activity-has-reminder").CheckAsync();
        await page.GetByTestId("activity-has-deadline").CheckAsync();
        await page.GetByTestId("activity-group").SelectOptionAsync(new SelectOptionValue { Value = "new" });
        await page.GetByTestId("activity-new-group").FillAsync("Music");
        await page.GetByTestId("activity-description").FillAsync("Scales and songs");
        await TrackerJourneyTests.AssertFitsAsync(page);

        // The dark theme: other colors, the same layout.
        var name = page.GetByTestId("activity-name");
        var light = await name.EvaluateAsync<string>("e => getComputedStyle(e).color");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        Assert.NotEqual(light, await name.EvaluateAsync<string>("e => getComputedStyle(e).color"));
        await TrackerJourneyTests.AssertFitsAsync(page);

        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/activities$"));
        await page.Locator(".activity-info").Filter(new() { HasText = "Guitar practice" }).ClickAsync();

        await Expect(page.GetByTestId("activity-icon")).ToHaveValueAsync("🎸");
        await Expect(page.GetByTestId("activity-unit")).ToHaveValueAsync("min");
        await Expect(page.GetByTestId("activity-times-per-day")).ToHaveValueAsync("2");
        await page.GetByTestId("activity-advanced").Locator("summary").ClickAsync();
        await Expect(page.GetByTestId("goal-target")).ToHaveValueAsync("300");
        await Expect(page.GetByTestId("activity-archived")).Not.ToBeCheckedAsync();
        await TrackerJourneyTests.AssertFitsAsync(page); // with the archive switch, the delete button and the roadmap
    }
}
