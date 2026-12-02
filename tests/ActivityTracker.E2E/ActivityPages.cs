using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Steps shared by the journeys that need an activity (the Activities tab has no templates since #119).</summary>
internal static class ActivityPages
{
    /// <summary>Creates a Check activity in the editor, back on the Activities tab (its week).</summary>
    public static async Task AddAsync(IPage page, string baseUrl, string name)
    {
        await page.GotoAsync(baseUrl + "activities/new");
        await page.GetByTestId("activity-name").FillAsync(name);
        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(Row(page, name)).ToBeVisibleAsync();
    }

    /// <summary>The activity's row in the Activities tab's week.</summary>
    public static ILocator Row(IPage page, string name) =>
        page.GetByTestId("activity-week-row").Filter(new() { HasText = name });

    /// <summary>Opens the activity's editor from its row in the Activities tab's week.</summary>
    public static Task OpenAsync(IPage page, string name) => Row(page, name).Locator("a.tw-name").ClickAsync();
}
