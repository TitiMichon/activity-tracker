using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Task heatmap (#41): a task ticked in Today shows on the "Tasks" heatmap, by day and by hour, on a phone.</summary>
[Collection(E2ECollection.Name)]
public class TaskHeatmapJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task A_ticked_task_shows_on_the_tasks_heatmap()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(360, 780);

        await page.GetByTestId("day-add-input").FillAsync("Repair the car");
        await page.GetByTestId("day-add-input").PressAsync("Enter");
        await page.GetByTestId("day-task").Filter(new() { HasText = "Repair the car" }).Locator(".todo-check").CheckAsync();
        await Expect(page.GetByTestId("day-summary")).ToHaveTextAsync("1 / 1 done");

        await page.GetByRole(AriaRole.Link, new() { Name = "Activities" }).ClickAsync();
        await page.GetByTestId("activities-view-stats").ClickAsync();
        await page.GetByTestId("tasks-chip").ClickAsync();

        var panel = page.GetByTestId("task-heatmap-panel");
        await Expect(panel.GetByTestId("stat-tasks-done")).ToHaveTextAsync("1");
        await Expect(panel.Locator(".heatmap-cells .hm-cell.l4")).ToHaveCountAsync(1);
        await Expect(panel.Locator(".heatmap-cells .hm-cell.l4")).ToHaveAttributeAsync("title", new System.Text.RegularExpressions.Regex(": 1 task done$"));
        var overflows = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth");
        Assert.False(overflows);

        await page.ReloadAsync();
        await page.GetByTestId("heatmap-settings").ClickAsync();
        await page.GetByRole(AriaRole.Group, new() { Name = "Grid" }).GetByRole(AriaRole.Button, new() { Name = "Hours" }).ClickAsync();
        var hours = page.GetByTestId("task-week-hour-panel");
        await Expect(hours.GetByTestId("stat-timed-entries")).ToHaveTextAsync("1");
        await Expect(hours.Locator(".wh-grid .hm-cell.l4")).ToHaveCountAsync(1);
    }
}
