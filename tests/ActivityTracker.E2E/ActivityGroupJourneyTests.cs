using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// Activity groups (#43) on a phone: a group created from the activity editor, the Activities list folded by group
/// (kept after a reload), and the calendar filter and the Activities stats' chip of the group.
/// </summary>
[Collection(E2ECollection.Name)]
public class ActivityGroupJourneyTests(AppFixture app)
{
    private async Task AddActivityAsync(IPage page, string name, string? group = null, string? newGroup = null)
    {
        await page.GotoAsync(app.BaseUrl + "activities/new");
        await page.GetByTestId("activity-name").FillAsync(name);
        if (group is not null || newGroup is not null)
        {
            await page.GetByTestId("activity-advanced").Locator("summary").ClickAsync();
        }

        if (newGroup is not null)
        {
            await page.GetByTestId("activity-group").SelectOptionAsync(new SelectOptionValue { Value = "new" });
            await page.GetByTestId("activity-new-group").FillAsync(newGroup);
        }
        else if (group is not null)
        {
            await page.GetByTestId("activity-group").SelectOptionAsync(new SelectOptionValue { Label = group });
        }

        await page.GetByTestId("activity-save").ClickAsync();
        await Expect(ActivityPages.Row(page, name)).ToBeVisibleAsync();
    }

    private static async Task AssertFitsAsync(IPage page)
    {
        var wide = await page.EvaluateAsync<string[]>(@"() => {
            const w = document.documentElement.clientWidth;
            return [...document.querySelectorAll('body *')]
                .filter(e => e.getBoundingClientRect().right > w + 0.5)
                .map(e => e.tagName.toLowerCase() + (e.className ? '.' + String(e.className).trim().replace(/\s+/g, '.') : '') + ' ' + Math.round(e.getBoundingClientRect().right) + 'px');
        }");
        Assert.True(wide.Length == 0, "Wider than the phone: " + string.Join(", ", wide));
        Assert.False(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth"));
    }

    [E2EFact]
    public async Task Activities_are_grouped_folded_and_filtered_by_group()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);

        await AddActivityAsync(page, "Run", newGroup: "Health");
        await AddActivityAsync(page, "Swimming in the lake", group: "Health");
        await AddActivityAsync(page, "Guitar");

        // The list (#119): a light header above each group's blocks.
        await page.GetByTestId("activities-view-list").ClickAsync();
        var heads = page.GetByTestId("group-head");
        await Expect(heads.Locator(".group-name")).ToHaveTextAsync(["Health", "No group"]);
        await Expect(page.GetByTestId("activity-section").First.GetByTestId("activity-block")).ToHaveCountAsync(2);
        await Expect(page.GetByTestId("group-item")).ToContainTextAsync("Health");
        await AssertFitsAsync(page);

        await heads.First.ClickAsync();
        var blocks = page.GetByTestId("activity-block");
        await Expect(blocks.Filter(new() { HasText = "Run" })).ToHaveCountAsync(0);
        await page.ReloadAsync();
        await Expect(page.GetByTestId("group-head").First).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(blocks.Filter(new() { HasText = "Guitar" })).ToBeVisibleAsync();
        await Expect(blocks.Filter(new() { HasText = "Run" })).ToHaveCountAsync(0);

        // Logged from today's day panel (#115), then filtered in the week.
        await page.GotoAsync(app.BaseUrl + "calendar?view=week");
        await page.Locator("[data-testid=week-day].today").ClickAsync();
        await page.GetByTestId("day-panel-add").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Log Run" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Log Guitar" }).ClickAsync();
        await page.GetByTestId("day-panel-close").ClickAsync();
        await Expect(page.GetByTestId("day-panel")).ToHaveCountAsync(0);
        var today = page.Locator("[data-testid=week-day].today");
        await Expect(today).ToContainTextAsync("Guitar");
        await page.GetByTestId("calendar-filter").SelectOptionAsync(new SelectOptionValue { Label = "🗂️ Health" });
        await Expect(today).Not.ToContainTextAsync("Guitar");
        await Expect(today).ToContainTextAsync("Run");
        await AssertFitsAsync(page);

        // The heatmap is in the Activities tab's stats (#119).
        await page.GetByRole(AriaRole.Link, new() { Name = "Activities" }).ClickAsync();
        await page.GetByTestId("activities-view-stats").ClickAsync();
        await page.GetByTestId("group-chip").ClickAsync();
        var panel = page.GetByTestId("heatmap-panel");
        await Expect(panel.Locator("h2")).ToHaveTextAsync("Health");
        await Expect(panel.GetByTestId("stat-active-days")).ToHaveTextAsync("1");
        await AssertFitsAsync(page);
    }
}
