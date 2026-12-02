using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Steps shared by the journeys that need an activity.</summary>
internal static class ActivityPages
{
    /// <summary>Creates an activity in the editor (a quantity of 30 min a step since #132), back on the Activities tab (its list).</summary>
    public static async Task AddAsync(IPage page, string baseUrl, string name)
    {
        await page.GotoAsync(baseUrl + "activities/new");
        await page.GetByTestId("activity-name").FillAsync(name);
        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(Row(page, name)).ToBeVisibleAsync();
    }

    /// <summary>The activity's row in the Activities tab's list (archived ones included).</summary>
    public static ILocator Row(IPage page, string name) =>
        page.Locator(".activity-row").Filter(new() { HasText = name });

    /// <summary>Opens the activity's editor from its row in the Activities tab's list.</summary>
    public static Task OpenAsync(IPage page, string name) => Row(page, name).Locator(".activity-info").ClickAsync();
}
