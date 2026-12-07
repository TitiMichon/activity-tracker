using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using Bunit;

namespace ActivityTracker.Web.Tests;

public class SubtaskViewTests : WebTestBase
{
    private TaskItem Cleanup(params string[] steps)
    {
        var task = Sync(Tracker.AddTaskAsync("Cleanup", TodoList.TodayId));
        foreach (var step in steps)
        {
            Sync(Tracker.AddSubtaskAsync(task.Id, step));
        }

        return task;
    }

    private static IRenderedComponent<ActivityTracker.UI.Pages.TodoListPage> Open(IRenderedComponent<ActivityTracker.UI.Pages.TodoListPage> cut)
    {
        cut.Find("[data-testid=list-item] .todo-title").Click();
        return cut;
    }

    private static IReadOnlyList<string> Steps(IRenderedComponent<ActivityTracker.UI.Pages.TodoListPage> cut) =>
        cut.FindAll("[data-testid=subtask] .subtask-title").Select(i => i.GetAttribute("value")!).ToList();

    [Fact]
    public void A_simple_task_has_no_progress_chip()
    {
        Cleanup();

        Assert.Empty(RenderToday().FindAll("[data-testid=subtask-progress]"));
    }

    [Fact]
    public void Steps_are_added_from_the_edit_panel_and_counted_on_the_task()
    {
        Cleanup();
        var cut = Open(RenderList(TodoList.TodayId));

        cut.Find("[data-testid=subtask-add-input]").Input(" Windows ");
        cut.Find("form.subtask-add").Submit();
        cut.Find("[data-testid=subtask-add-input]").Input("Floor");
        cut.Find("form.subtask-add").Submit();

        cut.WaitForAssertion(() => Assert.Equal(["Windows", "Floor"], Steps(cut)));
        Assert.Equal("0/2", cut.Find("[data-testid=subtask-progress]").TextContent);
        Assert.Equal("", cut.Find("[data-testid=subtask-add-input]").GetAttribute("value"));
    }

    [Fact]
    public void Ticking_every_step_ticks_the_task_and_unticking_reopens_it()
    {
        var task = Cleanup("Windows", "Floor");
        var cut = Open(RenderList(TodoList.TodayId));

        cut.Find("[aria-label='Done: Windows']").Change(true);
        cut.WaitForAssertion(() => Assert.Equal("1/2", cut.Find("[data-testid=subtask-progress]").TextContent));
        Assert.False(Tracker.GetTask(task.Id)!.IsDone);

        cut.Find("[aria-label='Done: Floor']").Change(true);
        cut.WaitForAssertion(() => Assert.Contains("done", cut.Find("[data-testid=list-item]").ClassName));
        Assert.Contains("full", cut.Find("[data-testid=subtask-progress]").ClassName);

        cut.Find("[aria-label='Done: Floor']").Change(false);
        cut.WaitForAssertion(() => Assert.DoesNotContain("done", cut.Find("[data-testid=list-item]").ClassName));
    }

    [Fact]
    public void The_task_can_stay_open_when_every_step_is_done()
    {
        var task = Cleanup("Windows");
        var cut = Open(RenderList(TodoList.TodayId));

        Assert.True(cut.Find("[data-testid=subtask-auto]").HasAttribute("checked"));
        cut.Find("[data-testid=subtask-auto]").Change(false);
        cut.Find("[aria-label='Done: Windows']").Change(true);

        Assert.True(Tracker.GetTask(task.Id)!.KeepOpenWhenSubtasksDone);
        Assert.False(Tracker.GetTask(task.Id)!.IsDone);
    }

    [Fact]
    public void Steps_are_renamed_but_a_blank_title_is_ignored()
    {
        var task = Cleanup("Windws");
        var cut = Open(RenderList(TodoList.TodayId));

        cut.Find("[data-testid=subtask] .subtask-title").Change("Windows");
        Assert.Equal("Windows", task.Subtasks[0].Title);

        cut.Find("[data-testid=subtask] .subtask-title").Change("  ");
        Assert.Equal("Windows", task.Subtasks[0].Title);
        cut.WaitForAssertion(() => Assert.Equal(["Windows"], Steps(cut)));
    }

    [Fact]
    public void Steps_are_reordered_with_the_arrows()
    {
        Cleanup("Windows", "Floor", "Dust");
        var cut = Open(RenderList(TodoList.TodayId));

        Assert.True(cut.Find("[aria-label='Move Windows up']").HasAttribute("disabled"));
        Assert.True(cut.Find("[aria-label='Move Dust down']").HasAttribute("disabled"));
        cut.Find("[aria-label='Move Dust up']").Click();
        cut.WaitForAssertion(() => Assert.Equal(["Windows", "Dust", "Floor"], Steps(cut)));
        cut.Find("[aria-label='Move Windows down']").Click();
        cut.WaitForAssertion(() => Assert.Equal(["Dust", "Windows", "Floor"], Steps(cut)));
    }

    [Fact]
    public void Deleting_a_step_can_be_undone()
    {
        var task = Cleanup("Windows", "Floor");
        var toast = Render<ToastHost>();
        var cut = Open(RenderList(TodoList.TodayId));

        cut.Find("[aria-label='Delete Windows']").Click();
        cut.WaitForAssertion(() => Assert.Equal(["Floor"], Steps(cut)));
        Assert.Equal("0/1", cut.Find("[data-testid=subtask-progress]").TextContent);

        toast.WaitForAssertion(() => Assert.Contains("“Windows” deleted", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.Equal(["Windows", "Floor"], task.Subtasks.Select(s => s.Title));
    }

    [Fact]
    public void Untick_all_reopens_a_finished_list_with_undo()
    {
        var task = Cleanup("Milk", "Bread");
        foreach (var step in task.Subtasks.ToList())
        {
            Sync(Tracker.SetSubtaskDoneAsync(task.Id, step.Id, true));
        }

        var toast = Render<ToastHost>();
        var cut = Open(RenderList(TodoList.TodayId));

        cut.Find("[data-testid=subtask-untick-all]").Click();

        Assert.False(Tracker.GetTask(task.Id)!.IsDone);
        cut.WaitForAssertion(() => Assert.Equal("0/2", cut.Find("[data-testid=subtask-progress]").TextContent));
        Assert.Empty(cut.FindAll("[data-testid=subtask-untick-all]"));

        toast.WaitForAssertion(() => Assert.Contains("“Cleanup” unticked", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.True(Tracker.GetTask(task.Id)!.IsDone);
        Assert.All(task.Subtasks, s => Assert.True(s.Done));
    }

    [Fact]
    public void Backlog_tasks_show_their_progress_too()
    {
        var task = Sync(Tracker.AddTaskAsync("Groceries"));
        Sync(Tracker.AddSubtaskAsync(task.Id, "Milk"));

        var cut = RenderBacklog();

        Assert.Equal("0/1", cut.Find("[data-testid=list-item] [data-testid=subtask-progress]").TextContent);
        cut.Find("[data-testid=list-item] .todo-title").Click();
        Assert.Single(cut.FindAll("[data-testid=subtask]"));
    }
}
