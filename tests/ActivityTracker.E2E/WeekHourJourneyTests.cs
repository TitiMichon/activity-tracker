using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Weekday × hour heatmap (#42): an entry logged now shows in its slot, on a phone without horizontal scrolling.</summary>
[Collection(E2ECollection.Name)]
public class WeekHourJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Hours_grid_shows_when_entries_happen_and_fits_a_phone()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);

        // One entry logged now (an activity: trackers are not on this heatmap since #100).
        await ActivityPages.AddAsync(page, app.BaseUrl, "Sport");
        await page.GetByRole(AriaRole.Link, new() { Name = "Today" }).ClickAsync();
        await UserJourneyTests.LogOnTodayAsync(page, "Sport");

        // In the Activities tab's stats (#119), behind the settings icon.
        await page.GetByRole(AriaRole.Link, new() { Name = "Activities" }).ClickAsync();
        await page.GetByTestId("activities-view-stats").ClickAsync();
        await page.GetByTestId("heatmap-settings").ClickAsync();
        await page.GetByRole(AriaRole.Group, new() { Name = "Grid" }).GetByRole(AriaRole.Button, new() { Name = "Hours" }).ClickAsync();

        var panel = page.GetByTestId("week-hour-panel");
        await Expect(panel.GetByTestId("stat-timed-entries")).ToHaveTextAsync("1");
        await Expect(panel.Locator(".wh-grid .hm-cell")).ToHaveCountAsync(7 * 24);
        await Expect(panel.Locator(".wh-grid .hm-cell.l4")).ToHaveCountAsync(1);

        // Wide fonts (the Linux release runner falls back to one) must not make the page scroll either.
        await page.AddStyleTagAsync(new() { Content = "* { font-family: Verdana, 'DejaVu Sans', sans-serif !important; }" });
        var wide = await page.EvaluateAsync<string[]>(@"() => {
            const w = document.documentElement.clientWidth;
            return [...document.querySelectorAll('body *')]
                .filter(e => e.getBoundingClientRect().right > w + 0.5)
                .map(e => e.tagName.toLowerCase() + (e.className ? '.' + String(e.className).trim().replace(/\s+/g, '.') : '') + ' ' + Math.round(e.getBoundingClientRect().right) + 'px');
        }");
        Assert.True(wide.Length == 0, "Wider than the phone: " + string.Join(", ", wide));
        var cellWidth = await panel.Locator(".wh-grid .hm-cell").First.EvaluateAsync<double>("e => e.getBoundingClientRect().width");
        Assert.True(cellWidth >= 6, $"Cells are {cellWidth}px wide");
    }
}
