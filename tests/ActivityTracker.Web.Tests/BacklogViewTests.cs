using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

public class BacklogViewTests : WebTestBase
{
    [Fact]
    public void Adding_to_the_backlog_keeps_the_task_off_today()
    {
        var cut = Render<BacklogList>();

        cut.Find("[data-testid=backlog-add-input]").Input("Repair the car");
        cut.Find("form.todo-add").Submit();

        var task = Assert.Single(Tracker.Tasks);
        Assert.Null(task.PlannedDay);
        cut.WaitForAssertion(() => Assert.Contains("Repair the car", cut.Find("[data-testid=backlog-task]").TextContent));
        Assert.Equal("1 task", cut.Find("[data-testid=backlog-count]").TextContent);
        Assert.Empty(Tracker.TasksToday());
    }

    [Fact]
    public void Sorted_by_due_date_with_badges_and_soon_highlighted()
    {
        Sync(Tracker.AddTaskAsync("Window"));
        Sync(Tracker.AddTaskAsync("Taxes", dueDate: Today.AddDays(10)));
        Sync(Tracker.AddTaskAsync("Gift", dueDate: Today.AddDays(2)));
        Sync(Tracker.AddTaskAsync("Dentist", plannedDay: Today.AddDays(1)));
        Sync(Tracker.AddTaskAsync("Today's", plannedDay: Today));

        var rows = Render<BacklogList>().FindAll("[data-testid=backlog-task]");

        Assert.Equal(["Gift", "Taxes", "Window", "Dentist"], rows.Select(r => r.QuerySelector(".todo-title > span")!.TextContent));
        Assert.Contains("soon", rows[0].ClassName);
        Assert.Equal("due in 2 days", rows[0].QuerySelector("[data-testid=task-tag]")!.TextContent);
        Assert.DoesNotContain("soon", rows[1].ClassName);
        Assert.Null(rows[2].QuerySelector("[data-testid=task-tag]"));
        Assert.Equal("planned tomorrow", rows[3].QuerySelector("[data-testid=task-tag]")!.TextContent);
    }

    [Fact]
    public void Plan_for_today_moves_the_task_to_today_with_undo()
    {
        var task = Sync(Tracker.AddTaskAsync("Repair the car"));
        var toast = Render<ToastHost>();
        var cut = Render<BacklogList>();

        cut.Find("[data-testid=backlog-task] .todo-title").Click();
        cut.Find("[data-testid=task-planned-today]").Click();

        Assert.Equal(Today, Tracker.GetTask(task.Id)!.PlannedDay);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=backlog-task]")));
        toast.WaitForAssertion(() => Assert.Contains("“Repair the car” planned for today", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.Null(Tracker.GetTask(task.Id)!.PlannedDay);
    }

    [Fact]
    public void Plan_for_a_picked_day()
    {
        var task = Sync(Tracker.AddTaskAsync("Change the window"));
        var cut = Render<BacklogList>();
        cut.Find("[data-testid=backlog-task] .todo-title").Click();

        Assert.Equal("", cut.Find("[data-testid=task-planned-input]").GetAttribute("value") ?? "");
        Assert.Empty(cut.FindAll("[data-testid=task-planned-clear]"));
        cut.Find("[data-testid=task-planned-input]").Change(Today.AddDays(5).ToString("yyyy-MM-dd"));

        Assert.Equal(Today.AddDays(5), Tracker.GetTask(task.Id)!.PlannedDay);
        cut.WaitForAssertion(() => Assert.Contains("planned Sat 21 Nov", cut.Find("[data-testid=backlog-task]").TextContent));
    }

    [Fact]
    public void Ticking_a_backlog_task_can_be_undone()
    {
        var task = Sync(Tracker.AddTaskAsync("Repair the car"));
        var toast = Render<ToastHost>();
        var cut = Render<BacklogList>();

        cut.Find("[data-testid=backlog-task] .todo-check").Change(true);

        Assert.True(Tracker.GetTask(task.Id)!.IsDone);
        toast.WaitForAssertion(() => Assert.Contains("“Repair the car” done", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.False(Tracker.GetTask(task.Id)!.IsDone);
    }

    [Fact]
    public void A_planned_task_of_today_goes_back_to_the_backlog_but_a_due_one_stays()
    {
        var planned = Sync(Tracker.AddTaskAsync("Groceries", plannedDay: Today));
        var rent = Sync(Tracker.AddTaskAsync("Pay the rent", plannedDay: Today, dueDate: Today));
        var toast = Render<ToastHost>();
        var cut = Render<DayList>();

        cut.FindAll("[data-testid=day-task]").Single(r => r.TextContent.Contains("Groceries")).QuerySelector(".todo-title")!.Click();
        cut.Find("[data-testid=task-planned-clear]").Click();

        Assert.Null(Tracker.GetTask(planned.Id)!.PlannedDay);
        Assert.Equal(planned.Id, Assert.Single(Tracker.Backlog()).Id);
        toast.WaitForAssertion(() => Assert.Contains("“Groceries” moved to the backlog", toast.Markup));

        cut.FindAll("[data-testid=day-task]").Single(r => r.TextContent.Contains("Pay the rent")).QuerySelector(".todo-title")!.Click();
        cut.Find("[data-testid=task-planned-clear]").Click();

        Assert.Null(Tracker.GetTask(rent.Id)!.PlannedDay);
        Assert.Contains(Tracker.TasksToday(), t => t.Id == rent.Id); // still due today
        toast.WaitForAssertion(() => Assert.Contains("“Pay the rent” has no planned day", toast.Markup));
    }

[Fact]
    public void The_backlog_is_in_the_todo_tab_with_todays_tasks_and_today_keeps_only_its_own()
    {
        Sync(Tracker.AddTaskAsync("Repair the car"));
        Sync(Tracker.AddTaskAsync("Buy milk", plannedDay: Today));

        var today = Render<Home>();
        Assert.Empty(today.FindAll("[data-testid=backlog]"));
        Assert.Contains("Buy milk", today.Find("[data-testid=day-list]").TextContent);

        var todo = Render<TodoPage>();
        Assert.Contains("Repair the car", todo.Find("[data-testid=backlog]").TextContent);
        Assert.Contains("Buy milk", todo.Find("[data-testid=todo-today]").TextContent);

        todo.Find("[data-testid=todo-task] input[type=checkbox]").Change(true);
        todo.WaitForAssertion(() => Assert.True(Tracker.Tasks.Single(t => t.Title == "Buy milk").IsDone));
    }
}