using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

public class TaskHeatmapViewTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    /// <summary>Adds a task ticked at <paramref name="at"/> (the fake clock cannot go back, so the time is set afterwards).</summary>
    private void TickAt(string title, DateTime at, Guid? activityId = null)
    {
        var task = Sync(Tracker.AddTaskAsync(title, activityId: activityId));
        Sync(Tracker.SetTaskDoneAsync(task.Id, true));
        task.DoneAt = at;
        Sync(Tracker.SaveTaskAsync(task));
    }

    [Fact]
    public void The_tasks_done_have_their_heatmap_under_the_activities()
    {
        AddTemplate("sport");
        var friday = Today.AddDays(-3);
        TickAt("Repair the car", friday.ToDateTime(new TimeOnly(18, 0)));
        TickAt("Buy a present", friday.ToDateTime(new TimeOnly(19, 0)));
        Sync(Tracker.AddTaskAsync("Still to do"));
        Nav.NavigateTo("activities?view=stats");
        var cut = Render<ActivitiesPage>();

        var panel = cut.Find("[data-testid=task-heatmap-panel]");
        Assert.Equal("Tasks", panel.QuerySelector(".heatmap-name")!.TextContent);
        Assert.Single(cut.FindAll("[data-testid=heatmap-panel]")); // Sport's, above
        var cell = panel.QuerySelectorAll(".heatmap-cells .hm-cell.l4").Single();
        Assert.Equal("Fri 13 Nov 2026: 2 tasks done", cell.GetAttribute("title"));

        // A day of tasks has no day panel to open.
        cell.Click();
        Assert.Contains("view=stats", Nav.Uri);
    }

    [Fact]
    public void Without_tasks_done_there_is_no_tasks_heatmap()
    {
        AddTemplate("sport");
        Sync(Tracker.AddTaskAsync("Still to do"));
        Nav.NavigateTo("activities?view=stats");

        var cut = Render<ActivitiesPage>();

        Assert.Empty(cut.FindAll("[data-testid=task-heatmap-panel]"));
    }

    [Fact]
    public void Hours_grid_shows_when_tasks_are_ticked()
    {
        var music = AddTemplate("music");
        TickAt("Repair the car", Today.AddDays(-6).ToDateTime(new TimeOnly(19, 20)));
        TickAt("Learn to read notes", Today.ToDateTime(new TimeOnly(7, 5)), music.Id);

        Nav.NavigateTo("activities?view=stats&grid=hours");
        var cut = Render<ActivitiesPage>();

        var panel = cut.Find("[data-testid=task-week-hour-panel]");
        Assert.Single(cut.FindAll("[data-testid=week-hour-panel]")); // Music's
        Assert.Equal("2", panel.QuerySelector("[data-testid=stat-timed-entries]")!.TextContent);
        Assert.Equal("Tue 19:00–20:00: 1 task done", panel.QuerySelector(".hm-cell[data-day=Tuesday][data-hour='19']")!.GetAttribute("title"));
    }

    [Fact]
    public void Tasks_ticked_at_midnight_are_counted_apart()
    {
        TickAt("Repair the car", Today.ToDateTime(TimeOnly.MinValue));

        var cut = Render<WeekHourPanel>(p => p.Add(x => x.Tasks, true).Add(x => x.From, Today.AddDays(-30)).Add(x => x.To, Today));

        Assert.Contains("1 task done without a time of day (ticked at 00:00)", cut.Find("[data-testid=untimed]").TextContent);
    }
}
