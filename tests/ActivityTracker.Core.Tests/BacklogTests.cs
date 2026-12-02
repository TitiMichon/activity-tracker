using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

public class BacklogTests
{
    private static readonly Guid Holiday = Guid.NewGuid();

    private static TaskItem Task(string title, Guid? list = null, Guid? view = null, DateOnly? due = null, bool done = false) => new()
    {
        Title = title,
        ListId = list ?? TodoList.BacklogId,
        ViewIn = view,
        DueDate = due,
        DoneAt = done ? Monday.ToDateTime(new TimeOnly(9, 0)) : null,
    };

    [Fact]
    public void Holds_open_backlog_items_and_views_in_backlog_but_not_the_ones_due_by_today()
    {
        var tasks = new[]
        {
            Task("Window"),
            Task("Holiday item seen in Backlog", list: Holiday, view: TodoList.BacklogId),
            Task("Taxes", due: Monday.AddDays(20)),
            Task("Holiday item", list: Holiday),
            Task("Today", list: TodoList.TodayId),
            Task("Overdue", due: Monday.AddDays(-1)),
            Task("Due today", due: Monday),
            Task("Done", done: true),
        };

        var titles = Backlog.For(tasks, Monday).Select(t => t.Title);

        Assert.Equal(["Window", "Holiday item seen in Backlog", "Taxes"], titles);
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(0, null, false)]
    [InlineData(1, "due tomorrow", true)]
    [InlineData(3, "due in 3 days", true)]
    [InlineData(4, "due Fri 20 Nov", false)]
    public void Due_tag_and_soon_badge(int? dueOffset, string? expected, bool soon)
    {
        var task = Task("T", due: dueOffset is { } d ? Monday.AddDays(d) : null);

        Assert.Equal(expected, Backlog.DueTag(task, Monday));
        Assert.Equal(soon, Backlog.IsDueSoon(task, Monday));
    }
}
