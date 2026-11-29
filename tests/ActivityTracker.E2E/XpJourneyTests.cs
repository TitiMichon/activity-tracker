using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>XP and levels (#46): ticking a task earns XP shown in the Today header, kept after a reload, taken back by unticking.</summary>
[Collection(E2ECollection.Name)]
public class XpJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task A_ticked_task_earns_xp_and_unticking_takes_it_back()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);

        await Expect(page.GetByTestId("xp-level")).ToContainTextAsync("Lv 1");
        await page.GetByTestId("day-add-input").FillAsync("Repair the car");
        await page.GetByTestId("day-add-input").PressAsync("Enter");
        var task = page.GetByTestId("day-task").Filter(new() { HasText = "Repair the car" });
        await task.Locator(".todo-check").CheckAsync();

        await page.ReloadAsync();
        await page.GetByTestId("xp-level").ClickAsync();
        await Expect(page.GetByTestId("xp-today")).ToHaveTextAsync("+10 XP today");
        await Expect(page.GetByTestId("xp-progress")).ToHaveTextAsync("10 / 100 XP · 90 to level 2");
        await page.GetByText("How XP works").ClickAsync();
        var overflows = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth");
        Assert.False(overflows);

        await task.Locator(".todo-check").UncheckAsync();
        await Expect(page.GetByTestId("xp-today")).ToHaveTextAsync("+0 XP today");
    }
}
