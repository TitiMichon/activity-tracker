using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Steps shared by the journeys that need an activity.</summary>
internal static class ActivityPages
{
    /// <summary>Creates an activity in the editor (a quantity of 30 min a step since #132), back on the Activities tab (its list).</summary>
    /// <param name="pin">Pinned on Today (#143), so it can be logged there without being planned.</param>
    public static async Task AddAsync(IPage page, string baseUrl, string name, bool pin = true)
    {
        await page.GotoAsync(baseUrl + "activities/new");
        await page.GetByTestId("activity-name").FillAsync(name);
        if (pin)
        {
            await page.GetByTestId("activity-pin-today").CheckAsync();
        }

        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(Row(page, name)).ToBeVisibleAsync();
    }

    /// <summary>The activity's row in the Activities tab's list (archived ones included).</summary>
    public static ILocator Row(IPage page, string name) =>
        page.Locator(".activity-row").Filter(new() { HasText = name });

    /// <summary>Opens the activity's editor from its row in the Activities tab's list.</summary>
    public static Task OpenAsync(IPage page, string name) => Row(page, name).Locator(".activity-info").ClickAsync();
}
