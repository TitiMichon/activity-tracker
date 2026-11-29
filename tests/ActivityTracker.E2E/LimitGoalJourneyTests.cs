using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>"At most" goals (#36) end to end: set in the editor, exceeded from the tracker row, kept after a reload.</summary>
[Collection(E2ECollection.Name)]
public class LimitGoalJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Tracker_with_a_daily_limit_turns_red_once_exceeded()
    {
        var page = await app.NewPageAsync();

        await page.GetByTestId("tracker-add").ClickAsync();
        await page.GetByTestId("activity-name").FillAsync("Coffee");
        await page.GetByTestId("activity-has-goal").CheckAsync();
        await page.GetByTestId("goal-direction").SelectOptionAsync("AtMost");
        await page.GetByTestId("goal-target").FillAsync("2");
        await page.GetByTestId("goal-period").SelectOptionAsync("Day");
        await page.GetByTestId("activity-form").Locator("button[type=submit]").ClickAsync();

        var circle = page.GetByTestId("tracker").Filter(new() { HasText = "Coffee" }).Locator(".tracker-circle");
        await circle.ClickAsync();
        await circle.ClickAsync();
        await Expect(circle).ToHaveAttributeAsync("aria-label", "Coffee: 2 of at most 2");
        await Expect(circle).Not.ToHaveClassAsync(new System.Text.RegularExpressions.Regex(@"\bover\b"));

        await circle.ClickAsync();
        await Expect(circle).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(@"\bover\b"));

        await page.ReloadAsync();
        await Expect(page.GetByTestId("tracker").Filter(new() { HasText = "Coffee" }).Locator(".tracker-circle")).ToHaveAttributeAsync("aria-label", "Coffee: 3, over the limit of 2");
    }
}
