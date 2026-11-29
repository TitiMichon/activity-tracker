using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

public class TaskHeatmapTests
{
    private static readonly Guid Music = Guid.NewGuid();

    private static TaskItem DoneOn(DateOnly date, int hour = 18, Guid? activityId = null) => new()
    {
        Title = "Task",
        ActivityId = activityId,
        CreatedAt = date.AddDays(-3).ToDateTime(new TimeOnly(9, 0)),
        DoneAt = date.ToDateTime(new TimeOnly(hour, 15)),
    };

    private static TaskItem Open(Guid? activityId = null) => new() { Title = "Open", ActivityId = activityId, CreatedAt = Monday.ToDateTime(TimeOnly.MinValue) };

    [Fact]
    public void Each_done_task_counts_on_the_day_it_was_ticked()
    {
        var tasks = new[] { DoneOn(Monday), DoneOn(Monday, 20), DoneOn(Monday.AddDays(-2)), Open() };

        var map = TaskHeatmap.Build(tasks, null, Monday.AddDays(-6), Monday, DayOfWeek.Monday);

        var today = map.Cells.Single(c => c.Date == Monday);
        Assert.Equal(2, today.EntryCount);
        Assert.Equal(HeatmapBuilder.MaxLevel, today.Level);
        Assert.Null(today.Color);
        Assert.Equal(2, map.Cells.Single(c => c.Date == Monday.AddDays(-2)).Level);
        Assert.Equal(3, map.TotalEntries);
        Assert.Equal(2, map.ActiveDays);
        Assert.Equal(2, map.Max);
    }

    [Fact]
    public void Open_tasks_and_tasks_ticked_outside_the_period_are_left_out()
    {
        var tasks = new[] { Open(), DoneOn(Monday.AddDays(-30)), DoneOn(Monday.AddDays(1)) };

        var map = TaskHeatmap.Build(tasks, null, Monday.AddDays(-6), Monday, DayOfWeek.Monday);

        Assert.Equal(0, map.TotalEntries);
        Assert.All(map.Cells, c => Assert.Equal(0, c.Level));
    }

    [Fact]
    public void An_activity_counts_only_its_roadmap_tasks()
    {
        var tasks = new[] { DoneOn(Monday, activityId: Music), DoneOn(Monday), DoneOn(Monday, activityId: Guid.NewGuid()), Open(Music) };

        Assert.Equal(1, TaskHeatmap.Build(tasks, Music, Monday.AddDays(-6), Monday, DayOfWeek.Monday).TotalEntries);
        Assert.Equal(3, TaskHeatmap.Build(tasks, null, Monday.AddDays(-6), Monday, DayOfWeek.Monday).TotalEntries);
        Assert.Single(TaskHeatmap.Done(tasks, Music));
    }

    [Fact]
    public void By_hour_places_tasks_at_the_time_they_were_ticked()
    {
        var tuesday = Monday.AddDays(-6);
        var tasks = new[] { DoneOn(tuesday, 19), DoneOn(tuesday, 19), DoneOn(Monday, 7), DoneOn(Monday, 0, Music) };
        tasks[^1].DoneAt = Monday.ToDateTime(TimeOnly.MinValue);

        var map = TaskHeatmap.ByHour(tasks, null, Monday.AddDays(-30), Monday, DayOfWeek.Monday);

        Assert.Equal(2, map.Days[1][19].Count);
        Assert.Equal(1, map.Days[0][7].Count);
        Assert.Equal(3, map.TotalEntries);
        Assert.Equal(1, map.Untimed);
        Assert.Equal(DayOfWeek.Tuesday, map.BusiestDay);
        Assert.Equal(0, TaskHeatmap.ByHour(tasks, Music, Monday.AddDays(-30), Monday, DayOfWeek.Monday).TotalEntries);
    }

    [Theory]
    [InlineData(1, "1 task done")]
    [InlineData(3, "3 tasks done")]
    public void Count_text(int count, string expected) => Assert.Equal(expected, TaskHeatmap.CountText(count));

    [Fact]
    public async Task Ticking_a_task_puts_it_on_today_and_unticking_takes_it_off()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        var tracker = new TrackerService(EmptyStore(), time);
        await tracker.EnsureLoadedAsync();
        var task = await tracker.AddTaskAsync("Repair the car");

        await tracker.SetTaskDoneAsync(task.Id, true);
        var map = TaskHeatmap.Build(tracker.Tasks, null, tracker.Today.AddDays(-6), tracker.Today, DayOfWeek.Monday);
        Assert.Equal(1, map.Cells.Single(c => c.Date == Monday).EntryCount);

        await tracker.SetTaskDoneAsync(task.Id, false);
        Assert.Equal(0, TaskHeatmap.Build(tracker.Tasks, null, tracker.Today.AddDays(-6), tracker.Today, DayOfWeek.Monday).TotalEntries);
    }
}
