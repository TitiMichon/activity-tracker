using ActivityTracker.UI.Components;
using Bunit;

namespace ActivityTracker.Web.Tests;

public class TaskDatesViewTests : WebTestBase
{
    [Fact]
    public void The_editor_shows_both_dates_with_the_current_choice_pressed()
    {
        Sync(Tracker.AddTaskAsync("Taxes", plannedDay: Today, dueDate: Today.AddDays(7)));
        var cut = Render<DayList>();

        cut.Find("[data-testid=day-task] .todo-title").Click();

        Assert.Equal("2026-11-16", cut.Find("[data-testid=task-planned-input]").GetAttribute("value"));
        Assert.Equal("true", cut.Find("[data-testid=task-planned-today]").GetAttribute("aria-pressed"));
        Assert.Equal("2026-11-23", cut.Find("[data-testid=task-due-input]").GetAttribute("value"));
        Assert.Equal("true", cut.Find("[data-testid=task-due-next-week]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=task-due-tomorrow]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void A_due_date_is_set_with_a_quick_choice_and_undone()
    {
        var task = Sync(Tracker.AddTaskAsync("Pay the rent", plannedDay: Today));
        var toast = Render<ToastHost>();
        var cut = Render<DayList>();
        cut.Find("[data-testid=day-task] .todo-title").Click();

        cut.Find("[data-testid=task-due-tomorrow]").Click();

        Assert.Equal(Today.AddDays(1), Tracker.GetTask(task.Id)!.DueDate);
        cut.WaitForAssertion(() => Assert.Equal("due tomorrow", cut.Find("[data-testid=task-tag]").TextContent));
        Assert.NotEmpty(cut.FindAll("[data-testid=task-edit]")); // the editor stays open
        toast.WaitForAssertion(() => Assert.Contains("“Pay the rent” due tomorrow", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.Null(Tracker.GetTask(task.Id)!.DueDate);
    }

    [Fact]
    public void A_due_date_is_picked_and_cleared()
    {
        var task = Sync(Tracker.AddTaskAsync("Taxes", plannedDay: Today));
        var cut = Render<DayList>();
        cut.Find("[data-testid=day-task] .todo-title").Click();

        cut.Find("[data-testid=task-due-input]").Change("2026-12-04");
        Assert.Equal(new DateOnly(2026, 12, 4), Tracker.GetTask(task.Id)!.DueDate);

        cut.Find("[data-testid=task-due-clear]").Click();
        Assert.Null(Tracker.GetTask(task.Id)!.DueDate);
        Assert.Empty(cut.FindAll("[data-testid=task-due-clear]"));
    }

    [Fact]
    public void Next_week_plans_a_backlog_task_on_the_first_day_of_next_week()
    {
        var task = Sync(Tracker.AddTaskAsync("Change the window"));
        var cut = Render<BacklogList>();
        cut.Find("[data-testid=backlog-task] .todo-title").Click();

        cut.Find("[data-testid=task-planned-next-week]").Click();

        Assert.Equal(new DateOnly(2026, 11, 23), Tracker.GetTask(task.Id)!.PlannedDay);
        cut.WaitForAssertion(() => Assert.Contains("planned Mon 23 Nov", cut.Find("[data-testid=backlog-task]").TextContent));
    }

    [Fact]
    public void A_due_date_today_brings_a_backlog_task_to_today()
    {
        var task = Sync(Tracker.AddTaskAsync("Pay the rent"));
        var backlog = Render<BacklogList>();
        backlog.Find("[data-testid=backlog-task] .todo-title").Click();

        backlog.Find("[data-testid=task-due-today]").Click();

        backlog.WaitForAssertion(() => Assert.Empty(backlog.FindAll("[data-testid=backlog-task]")));
        var row = Render<DayList>().Find("[data-testid=day-task]");
        Assert.Contains("due-today", row.ClassName);
        Assert.Equal("due today", row.QuerySelector("[data-testid=task-tag]")!.TextContent);
        Assert.Null(Tracker.GetTask(task.Id)!.PlannedDay);
    }

    [Fact]
    public void Overdue_tasks_are_styled_until_done()
    {
        var task = Sync(Tracker.AddTaskAsync("Pay the rent", dueDate: Today.AddDays(-1)));
        var cut = Render<DayList>();

        Assert.Contains("overdue", cut.Find("[data-testid=day-task]").ClassName);

        cut.Find("[aria-label='Done: Pay the rent']").Change(true);

        cut.WaitForAssertion(() => Assert.DoesNotContain("overdue", cut.Find("[data-testid=day-task]").ClassName));
        Assert.True(Tracker.GetTask(task.Id)!.IsDone);
    }

    [Fact]
    public void A_due_date_soon_highlights_a_backlog_task()
    {
        Sync(Tracker.AddTaskAsync("Gift", dueDate: Today.AddDays(2)));

        Assert.Contains("soon", Render<BacklogList>().Find("[data-testid=backlog-task]").ClassName);
    }
}
