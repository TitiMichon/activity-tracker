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
    public void Tasks_chip_shows_the_tasks_done_per_day()
    {
        AddTemplate("sport");
        var friday = Today.AddDays(-3);
        TickAt("Repair the car", friday.ToDateTime(new TimeOnly(18, 0)));
        TickAt("Buy a present", friday.ToDateTime(new TimeOnly(19, 0)));
        Sync(Tracker.AddTaskAsync("Still to do"));
        Nav.NavigateTo("calendar?view=heatmap");
        var cut = Render<CalendarPage>();

        cut.Find("[data-testid=tasks-chip]").Click();

        Assert.Contains("activity=tasks", Nav.Uri);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=task-heatmap-panel]")));
        Assert.Empty(cut.FindAll("[data-testid=heatmap-panel]"));
        Assert.Contains("active", cut.Find("[data-testid=tasks-chip]").ClassList);
        Assert.DoesNotContain("active", cut.FindAll(".chips .chip").Single(c => c.TextContent.Trim() == "All").ClassList);
        Assert.Equal("Tasks", cut.Find("[data-testid=task-heatmap-panel] h2").TextContent);
        Assert.Equal("2", cut.Find("[data-testid=stat-tasks-done]").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=stat-task-days]").TextContent);
        Assert.Equal("2", cut.Find("[data-testid=stat-most-tasks]").TextContent);
        var cell = cut.FindAll(".heatmap-cells .hm-cell.l4").Single();
        Assert.Equal("Fri 13 Nov 2026: 2 tasks done", cell.GetAttribute("title"));
    }

    [Fact]
    public void A_day_of_tasks_does_not_open_the_day_view()
    {
        TickAt("Repair the car", Today.ToDateTime(new TimeOnly(9, 0)));
        Nav.NavigateTo("calendar?view=heatmap&activity=tasks");
        var cut = Render<CalendarPage>();

        cut.Find(".heatmap-cells .hm-cell.l4").Click();

        Assert.Contains("view=heatmap", Nav.Uri);
    }

    [Fact]
    public void A_selected_activity_shows_its_roadmap_tasks_below_its_heatmap()
    {
        var music = AddTemplate("music");
        var sport = AddTemplate("sport");
        Sync(Tracker.LogAsync(music.Id, 20, at: Today.ToDateTime(new TimeOnly(8, 0))));
        TickAt("Learn to read notes", Today.ToDateTime(new TimeOnly(9, 0)), music.Id);
        TickAt("Repair the car", Today.ToDateTime(new TimeOnly(9, 10)));
        Sync(Tracker.AddTaskAsync("Learn a partition", activityId: music.Id));

        Nav.NavigateTo($"calendar?view=heatmap&activity={music.Id}");
        var cut = Render<CalendarPage>();

        Assert.Single(cut.FindAll("[data-testid=heatmap-panel]"));
        var roadmap = cut.Find("[data-testid=task-heatmap-panel]");
        Assert.Equal($"{music.Name} roadmap", roadmap.QuerySelector("h2")!.TextContent);
        Assert.Equal("1", roadmap.QuerySelector("[data-testid=stat-tasks-done]")!.TextContent);
        Assert.Contains(music.Color, roadmap.QuerySelector(".heatmap-cells .hm-cell.l4")!.GetAttribute("style"));

        Nav.NavigateTo($"calendar?view=heatmap&activity={sport.Id}");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=task-heatmap-panel]")));
    }

    [Fact]
    public void Hours_grid_shows_when_tasks_are_ticked()
    {
        var music = AddTemplate("music");
        TickAt("Repair the car", Today.AddDays(-6).ToDateTime(new TimeOnly(19, 20)));
        TickAt("Learn to read notes", Today.ToDateTime(new TimeOnly(7, 5)), music.Id);

        Nav.NavigateTo("calendar?view=heatmap&grid=hours&activity=tasks");
        var cut = Render<CalendarPage>();

        var panel = cut.Find("[data-testid=task-week-hour-panel]");
        Assert.Empty(cut.FindAll("[data-testid=week-hour-panel]"));
        Assert.Equal("2", panel.QuerySelector("[data-testid=stat-timed-entries]")!.TextContent);
        Assert.Equal("Tue 19:00–20:00: 1 task done", panel.QuerySelector(".hm-cell[data-day=Tuesday][data-hour='19']")!.GetAttribute("title"));

        Nav.NavigateTo($"calendar?view=heatmap&grid=hours&activity={music.Id}");
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=week-hour-panel]")));
        var roadmap = cut.Find("[data-testid=task-week-hour-panel]");
        Assert.Equal($"{music.Name} roadmap", roadmap.QuerySelector("h2")!.TextContent);
        Assert.Equal("1", roadmap.QuerySelector("[data-testid=stat-timed-entries]")!.TextContent);
    }

    [Fact]
    public void Tasks_ticked_at_midnight_are_counted_apart()
    {
        TickAt("Repair the car", Today.ToDateTime(TimeOnly.MinValue));

        var cut = Render<WeekHourPanel>(p => p.Add(x => x.Tasks, true).Add(x => x.From, Today.AddDays(-30)).Add(x => x.To, Today));

        Assert.Contains("1 task done without a time of day (ticked at 00:00)", cut.Find("[data-testid=untimed]").TextContent);
    }
}
