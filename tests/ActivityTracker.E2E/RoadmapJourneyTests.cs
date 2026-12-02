using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Activity roadmaps (#38) end to end: steps added on the activity page, planned, ticked in Today, kept after a reload.</summary>
[Collection(E2ECollection.Name)]
public class RoadmapJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Roadmap_steps_are_planned_ticked_in_today_and_counted_on_the_activity()
    {
        var page = await app.NewPageAsync("activities/new");
        await page.GetByTestId("activity-name").FillAsync("Music");
        await page.GetByTestId("activity-save").ClickAsync();
        await ActivityPages.OpenAsync(page, "Music");

        var roadmap = page.GetByTestId("roadmap");
        foreach (var step in new[] { "Learn to read notes", "Learn a partition" })
        {
            await page.GetByTestId("roadmap-add-input").FillAsync(step);
            await page.GetByTestId("roadmap-add-input").PressAsync("Enter");
            await Expect(roadmap.GetByTestId("roadmap-task").Filter(new() { HasText = step })).ToBeVisibleAsync();
        }

        await Expect(page.GetByTestId("roadmap-progress")).ToHaveTextAsync("0 / 2 done");
        await roadmap.GetByTestId("roadmap-task").Filter(new() { HasText = "Learn to read notes" }).Locator(".todo-title").ClickAsync();
        await page.GetByTestId("task-planned-today").ClickAsync();
        await Expect(roadmap.GetByTestId("roadmap-task").First.GetByTestId("task-tag")).ToHaveTextAsync("today");

        await page.GotoAsync(app.BaseUrl);
        var todayTask = page.GetByTestId("day-task").Filter(new() { HasText = "Learn to read notes" });
        await Expect(todayTask.GetByTestId("task-activity-badge")).ToBeVisibleAsync();
        await todayTask.Locator(".todo-check").CheckAsync();
        await Expect(page.GetByTestId("day-summary")).ToHaveTextAsync("1 / 1 done");
        await page.GetByRole(AriaRole.Link, new() { Name = "Todo" }).ClickAsync();
        await Expect(page.GetByTestId("backlog-task").Filter(new() { HasText = "Learn a partition" }).GetByTestId("task-activity-badge")).ToBeVisibleAsync();

        await page.GotoAsync(app.BaseUrl + "activities");
        await page.ReloadAsync();
        await Expect(page.GetByTestId("activity-list")).ToContainTextAsync("🗺️ 1 / 2");
        await ActivityPages.OpenAsync(page, "Music");
        await Expect(page.GetByTestId("roadmap-progress")).ToHaveTextAsync("1 / 2 done");
    }
}
