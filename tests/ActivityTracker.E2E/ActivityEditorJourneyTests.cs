using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// The activity editor, back to its v1.6.0 design (#124), on a 320px phone with wide fonts: every section fits without
/// a sideways scroll, in the light and the dark theme, and there is no group field any more. New activities are
/// quantities with a step (#132): no Check or Scale to choose.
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
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "New activity" })).ToBeVisibleAsync();
        await Expect(page.GetByTestId("activity-group")).ToHaveCountAsync(0);
        await TrackerJourneyTests.AssertFitsAsync(page);

        await page.GetByTestId("activity-name").FillAsync("Guitar practice with a rather long name");
        await page.GetByRole(AriaRole.Button, new() { Name = "Icon 🎸" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "☺ Scale / options" })).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("activity-step")).ToHaveValueAsync("30");
        await page.GetByTestId("activity-unit").FillAsync("min");
        await page.GetByTestId("activity-step").FillAsync("20");

        await page.GetByTestId("activity-frequency").SelectOptionAsync("Weekly");
        var days = page.GetByRole(AriaRole.Group, new() { Name = "Days of week" });
        await days.GetByRole(AriaRole.Button, new() { Name = "Mo" }).ClickAsync();
        await days.GetByRole(AriaRole.Button, new() { Name = "We" }).ClickAsync();
        await page.GetByTestId("activity-times-per-day").FillAsync("2");
        await page.GetByTestId("activity-has-reminder").CheckAsync();
        await page.GetByTestId("activity-has-goal").CheckAsync();
        await page.GetByTestId("goal-direction").SelectOptionAsync("AtMost");
        await page.GetByTestId("goal-target").FillAsync("300");
        await TrackerJourneyTests.AssertFitsAsync(page);

        // The dark theme: other colors, the same layout.
        var name = page.GetByTestId("activity-name");
        var light = await name.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        Assert.NotEqual(light, await name.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
        await TrackerJourneyTests.AssertFitsAsync(page);

        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/activities$"));
        await ActivityPages.OpenAsync(page, "Guitar practice");

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Edit activity" })).ToBeVisibleAsync();
        await Expect(page.GetByTestId("activity-unit")).ToHaveValueAsync("min");
        await Expect(page.GetByTestId("activity-step")).ToHaveValueAsync("20");
        await Expect(page.GetByTestId("activity-times-per-day")).ToHaveValueAsync("2");
        await Expect(page.GetByTestId("goal-target")).ToHaveValueAsync("300");
        await TrackerJourneyTests.AssertFitsAsync(page); // with the roadmap, Delete and Archive
    }
}
