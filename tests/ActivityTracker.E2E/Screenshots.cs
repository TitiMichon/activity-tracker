using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Playwright;

namespace ActivityTracker.E2E;

/// <summary>
/// Captures screenshots of every page with realistic demo data (for docs and visual review).
/// Runs only when both E2E_APP_DIR and SCREENSHOT_DIR are set.
/// </summary>
[Collection(E2ECollection.Name)]
public class Screenshots(AppFixture app)
{
    public static string? OutputDir => Environment.GetEnvironmentVariable("SCREENSHOT_DIR");

    private static readonly Guid HolidayId = new("7d1c0c4e-8a65-4c1a-9a43-3b0f3f0d2a11");

    private static readonly Guid LitterId = new("2b6f0a8e-5d3c-4f1e-9b7a-6c2d1e0f3a44");

    [ScreenshotFact]
    public async Task Capture_all_pages()
    {
        Directory.CreateDirectory(OutputDir!);
        var json = DemoData(DateOnly.FromDateTime(DateTime.Today));

        foreach (var (name, width, height) in new[] { ("desktop", 1280, 900), ("mobile", 390, 844) })
        {
            var page = await app.NewPageAsync();
            await page.SetViewportSizeAsync(width, height);
            await page.EvaluateAsync("data => localStorage.setItem('activity-tracker:data', data)", json);

            foreach (var path in new[] { "", "calendar", "calendar?view=week", "activities?view=trackers", "activities", "activities?view=stats", "activities?view=stats&show=trackers", "activities?view=stats&grid=hours", "activities?view=stats&show=stats", "activities?view=stats&show=objectives", "todo", "todo/today", $"todo/{HolidayId}", "looks", "activities/new", $"track/{LitterId}" })
            {
                await page.GotoAsync(app.BaseUrl + path);
                await page.Locator("main.content h1").First.WaitForAsync();
                await page.WaitForTimeoutAsync(300);
                var file = $"{name}-{(path == "" ? "today" : path.Replace("?", "-").Replace("=", "-").Replace("&", "-"))}.png";
                await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(OutputDir!, file), FullPage = true });
            }

            await page.GotoAsync(app.BaseUrl);
            await page.GetByRole(AriaRole.Button, new() { Name = "Log Meditation" }).ClickAsync();
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(OutputDir!, $"{name}-quick-add-meditation.png") });
            await page.Context.CloseAsync();
        }
    }

    private static string DemoData(DateOnly today)
    {
        var random = new Random(42);
        var start = today.AddDays(-200);
        var activities = new[] { "music", "sport", "reading", "mood", "meditation" }
            .Select(k => ActivityTemplates.Create(k, start)).ToList();
        activities[3].IsTracker = true; // mood
        var water = ActivityTemplates.Create("water", start);
        water.IsTracker = true;
        activities.Add(water);
        // scheduled check trackers (#155): the litter every 3 days, due today; the bins on another weekday
        activities.Add(new Activity
        {
            Id = LitterId, Name = "Litter", Icon = "🐈", Color = "#a16207", Kind = ActivityKind.Check, IsTracker = true, StartDate = start,
            Schedule = new Schedule { Frequency = Frequency.EveryNDays, Interval = 3 },
        });
        activities.Add(new Activity
        {
            Name = "Bins", Icon = "🗑️", Color = "#64748b", Kind = ActivityKind.Check, IsTracker = true, StartDate = start,
            Schedule = new Schedule { Frequency = Frequency.Weekly, DaysOfWeek = [today.AddDays(2).DayOfWeek] },
        });
        var entries = new List<Entry>();
        for (var d = start; d <= today; d = d.AddDays(1))
        {
            foreach (var a in activities)
            {
                var chance = a.Schedule.Frequency != Frequency.None && a.IsTracker ? 0 : ScheduleCalculator.IsDue(a, d) ? 0.75 : 0.25;
                if (d == today || random.NextDouble() > chance)
                {
                    continue;
                }

                entries.Add(new Entry
                {
                    ActivityId = a.Id,
                    Timestamp = d.ToDateTime(new TimeOnly(random.Next(7, 22), random.Next(0, 60))),
                    Value = a.Kind == ActivityKind.Quantity ? random.Next(1, 7) * (a.DefaultValue ?? 1) / 2 : null,
                    OptionId = a.Kind == ActivityKind.Scale ? a.Options[Math.Min(4, random.Next(1, 6) + random.Next(0, 2) - 1)].Id : null,
                });
            }
        }

        entries.Add(new Entry { ActivityId = LitterId, Timestamp = today.AddDays(-3).ToDateTime(new TimeOnly(19, 0)) }); // due again today
        entries.Add(new Entry { ActivityId = activities[0].Id, Timestamp = today.ToDateTime(new TimeOnly(8, 10)), Value = 45, Note = "Scales + new song" });
        entries.Add(new Entry { ActivityId = activities[3].Id, Timestamp = today.ToDateTime(new TimeOnly(8, 30)), OptionId = "good" });
        var created = today.AddDays(-7).ToDateTime(new TimeOnly(20, 0));
        var tasks = new List<TaskItem>
        {
            new() { Title = "Groceries", ListId = TodoList.TodayId, CreatedAt = created },
            new() { Title = "Get a present for Sam", ListId = TodoList.TodayId, DueDate = today.AddDays(2), CreatedAt = created },
            new() { Title = "Pay the electricity bill", DueDate = today.AddDays(-1), CreatedAt = created },
            new() { Title = "Change the window seal", ListId = TodoList.TodayId, CreatedAt = created },
            new() { Title = "Call the garage", ListId = TodoList.TodayId, CreatedAt = created, DoneAt = today.ToDateTime(new TimeOnly(9, 15)) },
            new() { Title = "Repair the car", CreatedAt = created },
            new() { Title = "Book the dentist", DueDate = today.AddDays(3), CreatedAt = created },
            new() { Title = "File the taxes", DueDate = today.AddDays(24), CreatedAt = created },
            new() { Title = "Sort the photos", DueDate = today.AddDays(4), CreatedAt = created },
        };
        tasks.AddRange(new[] { "Passport", "Sunscreen", "Beach towels", "Train tickets" }.Select((title, i) => new TaskItem
        {
            Title = title, ListId = HolidayId, CreatedAt = created, ViewIn = i == 3 ? TodoList.TodayId : null,
            DoneAt = i == 0 ? today.ToDateTime(new TimeOnly(8, 0)) : null,
        }));
        var lists = new List<TodoList> { new() { Id = HolidayId, Name = "Holiday", Color = "#bae6fd", TextColor = "#0c4a6e", PinnedOnToday = true } };
        return TrackerJson.Serialize(new TrackerData { Activities = activities, Entries = entries, Tasks = tasks, Lists = lists, Upgrades = [TrackerUpgrades.TodoLists] });
    }
}

public sealed class ScreenshotFactAttribute : FactAttribute
{
    public ScreenshotFactAttribute()
    {
        if (string.IsNullOrEmpty(AppFixture.AppDir) || string.IsNullOrEmpty(Screenshots.OutputDir))
        {
            Skip = "Set E2E_APP_DIR and SCREENSHOT_DIR to capture screenshots.";
        }
    }
}
