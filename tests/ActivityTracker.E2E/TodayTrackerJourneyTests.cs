using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>The tracker circles at the top of Today (#97), on a small phone.</summary>
[Collection(E2ECollection.Name)]
public class TodayTrackerJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Every_circle_state_fits_a_small_phone_with_wide_fonts()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);
        await page.EvaluateAsync("data => localStorage.setItem('activity-tracker:data', data)", Data(DateOnly.FromDateTime(DateTime.Today)));
        await page.ReloadAsync();
        await page.AddStyleTagAsync(new() { Content = "* { font-family: Verdana, 'DejaVu Sans', sans-serif !important; }" });

        var trackers = page.GetByTestId("tracker");
        await Expect(trackers).ToHaveCountAsync(6);
        Assert.Equal("Mood: Great", await trackers.Nth(0).Locator(".tracker-circle").GetAttributeAsync("aria-label"));
        await Expect(trackers.Nth(1).GetByTestId("tracker-check-mark")).ToBeVisibleAsync();
        await Expect(trackers.Nth(2).GetByTestId("tracker-goal-mark")).ToBeVisibleAsync();
        await Expect(trackers.Nth(2).Locator(".tracker-circle")).ToHaveTextAsync("9");
        await Expect(trackers.Nth(3).GetByTestId("tracker-limit-mark")).ToBeVisibleAsync();
        await Expect(trackers.Nth(4).Locator(".tracker-circle")).ToHaveTextAsync("12500");
        await Expect(trackers.Nth(2).Locator(".tracker-label-icon")).ToHaveTextAsync("💧");
        await Expect(trackers.Nth(5).Locator(".tracker-name")).ToHaveTextAsync("A tracker with a long name");

        await TrackerJourneyTests.AssertFitsAsync(page);
        foreach (var circle in await page.Locator(".tracker-circle:not(.add)").AllAsync())
        {
            var box = await circle.BoundingBoxAsync();
            Assert.True(box is { Width: > 50 and < 54, Height: > 50 and < 54 }, $"A circle is {box?.Width}x{box?.Height}.");
        }

        foreach (var number in await page.Locator(".tracker-total").AllAsync())
        {
            var box = await number.BoundingBoxAsync();
            Assert.True(box is { Width: < 46 }, $"A number is {box?.Width}px wide, more than its circle.");
        }
    }

    private static string Data(DateOnly today)
    {
        var at = today.ToDateTime(new TimeOnly(8, 0));
        var mood = ActivityTemplates.Create("mood", today);
        var stretch = new Activity { Name = "Stretch", Icon = "🧘", Color = "#22c55e", Kind = ActivityKind.Check, StartDate = today };
        var water = new Activity { Name = "Water", Icon = "💧", Color = "#3b82f6", Kind = ActivityKind.Quantity, DailyGoal = 8, StartDate = today };
        var coffee = new Activity { Name = "Coffee", Icon = "", Color = "#f59e0b", Kind = ActivityKind.Quantity, DailyLimit = 3, StartDate = today };
        var steps = new Activity { Name = "Steps", Icon = "👣", Color = "#64748b", Kind = ActivityKind.Quantity, StartDate = today };
        var other = new Activity { Name = "A tracker with a long name", Icon = "", Color = "#ec4899", StartDate = today };
        Activity[] trackers = [mood, stretch, water, coffee, steps, other];
        for (var i = 0; i < trackers.Length; i++)
        {
            trackers[i].IsTracker = true;
            trackers[i].SortOrder = i;
        }

        List<Entry> entries =
        [
            new() { ActivityId = mood.Id, Timestamp = at, OptionId = mood.Options[^1].Id },
            new() { ActivityId = stretch.Id, Timestamp = at },
            new() { ActivityId = water.Id, Timestamp = at, Value = 9 },
            new() { ActivityId = coffee.Id, Timestamp = at, Value = 3 },
            new() { ActivityId = steps.Id, Timestamp = at, Value = 12500 },
        ];
        return TrackerJson.Serialize(new TrackerData { Activities = [.. trackers], Entries = entries });
    }
}
