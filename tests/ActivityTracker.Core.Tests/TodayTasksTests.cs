using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

public class TodayTasksTests
{
    private static readonly DateTime Created = Monday.AddDays(-10).ToDateTime(new TimeOnly(8, 0));

    private static readonly Guid Holiday = Guid.NewGuid();

    private static TaskItem Task(string title, Guid? list = null, Guid? view = null, DateOnly? due = null, DateTime? doneAt = null) => new()
    {
        Title = title,
        ListId = list ?? TodoList.BacklogId,
        ViewIn = view,
        DueDate = due,
        DoneAt = doneAt,
        CreatedAt = Created,
    };

    private static DateTime At(DateOnly day, int hour = 10) => day.ToDateTime(new TimeOnly(hour, 0));

    [Fact]
    public void Shows_todays_items_views_in_today_and_items_whose_date_has_come_in_list_order()
    {
        var tasks = new[]
        {
            Task("In Today", list: TodoList.TodayId),
            Task("Due today", due: Monday),
            Task("Holiday item seen in Today", list: Holiday, view: TodoList.TodayId),
            Task("Overdue", list: Holiday, due: Monday.AddDays(-2)),
            Task("Backlog"),
            Task("Holiday item seen in Backlog", list: Holiday, view: TodoList.BacklogId),
            Task("Holiday item"),
            Task("Due later", due: Monday.AddDays(4)),
        };

        var titles = TodayTasks.For(tasks, Monday).Select(t => t.Title);

        Assert.Equal(["In Today", "Due today", "Holiday item seen in Today", "Overdue"], titles);
    }

    [Fact]
    public void Done_items_stay_until_the_end_of_the_day_after_the_open_ones()
    {
        var tasks = new[]
        {
            Task("Ticked second", list: TodoList.TodayId, doneAt: At(Monday, 11)),
            Task("Ticked first", list: Holiday, view: TodoList.TodayId, doneAt: At(Monday, 9)),
            Task("Ticked yesterday", list: TodoList.TodayId, doneAt: At(Monday.AddDays(-1))),
            Task("Open", list: TodoList.TodayId),
            Task("Backlog ticked today", doneAt: At(Monday)),
        };

        Assert.Equal(["Open", "Ticked first", "Ticked second"], TodayTasks.For(tasks, Monday).Select(t => t.Title));
    }

    [Theory]
    [InlineData(-2, "overdue, was due Sat 14 Nov")]
    [InlineData(-1, "overdue, was due yesterday")]
    [InlineData(0, "due today")]
    [InlineData(1, "due tomorrow")]
    [InlineData(5, "due Sat 21 Nov")]
    [InlineData(null, null)]
    public void Tag_says_when_the_item_is_due(int? dueOffset, string? expected)
    {
        var task = Task("T", list: TodoList.TodayId, due: dueOffset is { } d ? Monday.AddDays(d) : null);

        Assert.Equal(expected, TodayTasks.Tag(task, Monday));
    }

    [Fact]
    public void Dates_from_another_year_show_the_year_and_done_items_have_no_tag()
    {
        Assert.Equal("overdue, was due Mon 15 Dec 2025", TodayTasks.Tag(Task("T", due: new DateOnly(2025, 12, 15)), Monday));
        Assert.Null(TodayTasks.Tag(Task("T", due: Monday.AddDays(-3), doneAt: At(Monday)), Monday));
    }
}
