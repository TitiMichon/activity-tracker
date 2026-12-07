using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>Tasks linked to an activity (#38) in Today and the backlog; the roadmap left the activity page (#156).</summary>
public class RoadmapViewTests : WebTestBase
{
    private Activity Music() => Add(new Activity
    {
        Name = "Music",
        Icon = "🎵",
        Color = "#8b5cf6",
        StartDate = Today.AddDays(-30),
    });

    private IRenderedComponent<ActivityEditorPage> Editor(Activity activity) =>
        Render<ActivityEditorPage>(p => p.Add(x => x.Id, activity.Id));

    [Fact]
    public void Deleting_the_activity_says_its_tasks_are_kept()
    {
        var cut = Editor(Music());

        cut.FindAll(".actions button").First(b => b.TextContent == "Delete").Click();

        Assert.Contains("Its tasks are kept.", cut.Markup);
    }

    [Fact]
    public void A_linked_task_shows_the_activity_in_today_and_the_backlog()
    {
        var music = Music();
        Sync(Tracker.AddTaskAsync("Learn to read notes", TodoList.TodayId, activityId: music.Id));
        Sync(Tracker.AddTaskAsync("Learn a partition", activityId: music.Id));
        Sync(Tracker.AddTaskAsync("Repair the car"));

        var today = RenderToday().Find("[data-testid=day-task]");
        Assert.Equal("🎵", today.QuerySelector("[data-testid=task-activity-badge]")!.TextContent.Trim());
        Assert.Contains("linked", today.ClassName);
        Assert.Contains("--c:#8b5cf6", today.GetAttribute("style"));

        var backlog = RenderBacklog().FindAll("[data-testid=list-item]");
        Assert.NotNull(backlog.Single(r => r.TextContent.Contains("Learn a partition")).QuerySelector("[data-testid=task-activity-badge]"));
        Assert.Null(backlog.Single(r => r.TextContent.Contains("Repair the car")).QuerySelector("[data-testid=task-activity-badge]"));
    }

    [Fact]
    public void A_task_is_linked_from_its_panel_with_undo()
    {
        var music = Music();
        var archived = Add(Check("Old"));
        Sync(Tracker.SetArchivedAsync(archived.Id, true));
        var task = Sync(Tracker.AddTaskAsync("Buy a metronome"));
        var toast = Render<ToastHost>();
        var cut = RenderBacklog();
        cut.Find("[data-testid=list-item] .todo-title").Click();

        var options = cut.FindAll("[data-testid=task-activity-select] option").Select(o => o.TextContent).ToList();
        Assert.Equal(["None", "🎵 Music"], options); // not the archived activity
        cut.Find("[data-testid=task-activity-select]").Change(music.Id.ToString());

        Assert.Equal(music.Id, Tracker.GetTask(task.Id)!.ActivityId);
        toast.WaitForAssertion(() => Assert.Contains("“Buy a metronome” in the 🎵 Music roadmap", toast.Markup));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=task-activity-badge]")));

        toast.Find(".toast .btn.link").Click();
        Assert.Null(Tracker.GetTask(task.Id)!.ActivityId);
    }

    [Fact]
    public void A_task_is_unlinked_from_its_panel()
    {
        var music = Music();
        var task = Sync(Tracker.AddTaskAsync("Buy a metronome", activityId: music.Id));
        var cut = RenderBacklog();
        cut.Find("[data-testid=list-item] .todo-title").Click();

        cut.Find("[data-testid=task-activity-select]").Change("");

        Assert.Null(Tracker.GetTask(task.Id)!.ActivityId);
    }
}
