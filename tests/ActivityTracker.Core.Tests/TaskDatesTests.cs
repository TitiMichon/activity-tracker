using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

public class TaskDatesTests
{
    private static TaskItem Task(DateOnly? due = null, DateOnly? planned = null, bool done = false) => new()
    {
        Title = "Pay the rent",
        DueDate = due,
        PlannedDay = planned,
        DoneAt = done ? new DateTime(2026, 11, 16, 8, 0, 0) : null,
    };

    [Fact]
    public void Quick_choices_are_today_tomorrow_and_the_start_of_next_week()
    {
        Assert.Equal(Monday, TaskDates.Quick(QuickDay.Today, Monday, DayOfWeek.Monday));
        Assert.Equal(Monday.AddDays(1), TaskDates.Quick(QuickDay.Tomorrow, Monday, DayOfWeek.Monday));
        Assert.Equal(Monday.AddDays(7), TaskDates.Quick(QuickDay.NextWeek, Monday, DayOfWeek.Monday));
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, 0, 7)] // Mon 16 -> Mon 23
    [InlineData(DayOfWeek.Monday, 6, 1)] // Sun 22 -> Mon 23
    [InlineData(DayOfWeek.Sunday, 0, 6)] // Mon 16 -> Sun 22
    [InlineData(DayOfWeek.Sunday, 6, 7)] // Sun 22 -> Sun 29
    public void Next_week_follows_the_first_day_of_the_week(DayOfWeek firstDay, int fromOffset, int daysLater)
    {
        var from = Monday.AddDays(fromOffset);

        var next = TaskDates.Quick(QuickDay.NextWeek, from, firstDay);

        Assert.Equal(from.AddDays(daysLater), next);
        Assert.Equal(firstDay, next.DayOfWeek);
    }

    [Fact]
    public void Labels_name_close_days()
    {
        Assert.Equal("today", TaskDates.Label(Monday, Monday));
        Assert.Equal("tomorrow", TaskDates.Label(Monday.AddDays(1), Monday));
        Assert.Equal("yesterday", TaskDates.Label(Monday.AddDays(-1), Monday));
        Assert.Equal("Mon 23 Nov", TaskDates.Label(Monday.AddDays(7), Monday));
        Assert.Equal("Fri 1 Jan 2027", TaskDates.Label(new DateOnly(2027, 1, 1), Monday));
    }

    [Fact]
    public void Urgency_comes_from_the_due_date()
    {
        Assert.Equal(TaskUrgency.Overdue, TaskDates.Urgency(Task(due: Monday.AddDays(-1)), Monday));
        Assert.Equal(TaskUrgency.DueToday, TaskDates.Urgency(Task(due: Monday), Monday));
        Assert.Equal(TaskUrgency.Soon, TaskDates.Urgency(Task(due: Monday.AddDays(Backlog.SoonDays)), Monday));
        Assert.Equal(TaskUrgency.None, TaskDates.Urgency(Task(due: Monday.AddDays(Backlog.SoonDays + 1)), Monday));
        Assert.Equal(TaskUrgency.None, TaskDates.Urgency(Task(planned: Monday.AddDays(-3)), Monday)); // carried over, no deadline
    }

    [Fact]
    public void Done_tasks_are_never_urgent()
    {
        Assert.Equal(TaskUrgency.None, TaskDates.Urgency(Task(due: Monday.AddDays(-1), done: true), Monday));
    }

    [Fact]
    public void A_due_date_puts_an_unplanned_task_in_today_and_it_is_overdue_after()
    {
        var task = Task(due: Monday.AddDays(2));

        Assert.Empty(TodayTasks.For([task], Monday));
        Assert.Single(Backlog.For([task], Monday));
        Assert.Single(TodayTasks.For([task], Monday.AddDays(2)));
        Assert.Empty(Backlog.For([task], Monday.AddDays(2)));
        Assert.Equal(TaskTiming.Overdue, TodayTasks.TimingOf(task, Monday.AddDays(3)));
        Assert.Single(TodayTasks.For([task], Monday.AddDays(3)));
    }

    [Fact]
    public void A_planned_day_later_than_the_due_date_still_shows_on_the_due_date()
    {
        var task = Task(due: Monday, planned: Monday.AddDays(5));

        Assert.Equal(TaskTiming.DueToday, TodayTasks.TimingOf(task, Monday));
    }
}
