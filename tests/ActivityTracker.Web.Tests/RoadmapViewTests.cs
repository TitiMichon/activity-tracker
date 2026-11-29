using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>Activity roadmaps (#38) on the activity page, and linked tasks in Today and the backlog.</summary>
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

    private static IReadOnlyList<string> Steps(IRenderedComponent<ActivityEditorPage> cut) =>
        cut.FindAll("[data-testid=roadmap-task] .todo-title > span:first-child").Select(s => s.TextContent).ToList();

    [Fact]
    public void Steps_are_added_from_the_activity_page_and_counted()
    {
        var music = Music();
        var cut = Editor(music);
        Assert.Contains("Ticking a step does not log the activity", cut.Find("[data-testid=roadmap]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=roadmap-progress]"));

        cut.Find("[data-testid=roadmap-add-input]").Input("Learn to read notes");
        cut.Find("[data-testid=roadmap] form.todo-add").Submit();
        cut.Find("[data-testid=roadmap-add-input]").Input("Learn a partition");
        cut.Find("[data-testid=roadmap] form.todo-add").Submit();

        cut.WaitForAssertion(() => Assert.Equal(["Learn to read notes", "Learn a partition"], Steps(cut)));
        Assert.Equal("0 / 2 done", cut.Find("[data-testid=roadmap-progress]").TextContent);
        Assert.All(Tracker.Roadmap(music.Id), t => Assert.Null(t.PlannedDay)); // in the backlog until planned
        Assert.Empty(cut.FindAll("[data-testid=roadmap] [data-testid=task-activity-badge]"));
    }

    [Fact]
    public void Ticking_a_step_counts_it_but_logs_nothing()
    {
        var music = Music();
        Sync(Tracker.AddTaskAsync("Learn to read notes", plannedDay: Today, activityId: music.Id));
        Sync(Tracker.AddTaskAsync("Learn a partition", plannedDay: Today.AddDays(4), activityId: music.Id));
        var cut = Editor(music);
        Assert.Equal(["today", "planned Fri 20 Nov"], cut.FindAll("[data-testid=roadmap-task] [data-testid=task-tag]").Select(t => t.TextContent));

        cut.Find("[aria-label='Done: Learn to read notes']").Change(true);

        cut.WaitForAssertion(() => Assert.Equal("1 / 2 done", cut.Find("[data-testid=roadmap-progress]").TextContent));
        Assert.Empty(Tracker.Entries);
    }

    [Fact]
    public void Steps_are_reordered_with_the_arrows()
    {
        var music = Music();
        Sync(Tracker.AddTaskAsync("Read notes", activityId: music.Id));
        Sync(Tracker.AddTaskAsync("Partition", activityId: music.Id));
        var cut = Editor(music);
        Assert.True(cut.Find("[aria-label='Move Read notes up']").HasAttribute("disabled"));

        cut.Find("[aria-label='Move Partition up']").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Partition", "Read notes"], Steps(cut)));
        Assert.Equal(["Partition", "Read notes"], Tracker.Roadmap(music.Id).Select(t => t.Title));
    }

    [Fact]
    public void A_new_activity_and_a_tracker_have_no_roadmap()
    {
        Assert.Empty(Render<ActivityEditorPage>().FindAll("[data-testid=roadmap]"));

        var water = Check("Water");
        water.IsTracker = true;
        Add(water);
        Assert.Empty(Editor(water).FindAll("[data-testid=roadmap]"));
    }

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
        Sync(Tracker.AddTaskAsync("Learn to read notes", plannedDay: Today, activityId: music.Id));
        Sync(Tracker.AddTaskAsync("Learn a partition", activityId: music.Id));
        Sync(Tracker.AddTaskAsync("Repair the car"));

        var today = Render<DayList>().Find("[data-testid=day-task]");
        Assert.Equal("🎵", today.QuerySelector("[data-testid=task-activity-badge]")!.TextContent.Trim());
        Assert.Contains("linked", today.ClassName);
        Assert.Contains("--c:#8b5cf6", today.GetAttribute("style"));

        var backlog = Render<BacklogList>().FindAll("[data-testid=backlog-task]");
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
        var cut = Render<BacklogList>();
        cut.Find("[data-testid=backlog-task] .todo-title").Click();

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
        var cut = Render<BacklogList>();
        cut.Find("[data-testid=backlog-task] .todo-title").Click();

        cut.Find("[data-testid=task-activity-select]").Change("");

        Assert.Null(Tracker.GetTask(task.Id)!.ActivityId);
    }

    [Fact]
    public void A_deleted_step_comes_back_at_its_place()
    {
        var music = Music();
        Sync(Tracker.AddTaskAsync("A", activityId: music.Id));
        Sync(Tracker.AddTaskAsync("B", activityId: music.Id));
        Sync(Tracker.AddTaskAsync("C", activityId: music.Id));
        var toast = Render<ToastHost>();
        var cut = Editor(music);

        cut.FindAll("[data-testid=roadmap-task] .todo-title")[1].Click();
        cut.Find("[data-testid=task-delete]").Click();
        cut.WaitForAssertion(() => Assert.Equal(["A", "C"], Steps(cut)));

        toast.Find(".toast .btn.link").Click();
        cut.WaitForAssertion(() => Assert.Equal(["A", "B", "C"], Steps(cut)));
    }

    [Fact]
    public void The_activities_list_shows_the_roadmap_progress()
    {
        var music = Music();
        var notes = Sync(Tracker.AddTaskAsync("Read notes", activityId: music.Id));
        Sync(Tracker.AddTaskAsync("Partition", activityId: music.Id));
        Sync(Tracker.SetTaskDoneAsync(notes.Id, true));

        Assert.Contains("🗺️ 1 / 2", Render<ActivitiesPage>().Find("[data-testid=activity-list]").TextContent);
    }
}
