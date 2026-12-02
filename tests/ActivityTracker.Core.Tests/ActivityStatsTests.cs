using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The Activities tab (#119): the week's squares, the list's status, the stats card, the order and old heatmap links.</summary>
public class ActivityWeekTests
{
    private static readonly DateOnly Wednesday = Monday.AddDays(2);

    private static Activity Weekdays(params DayOfWeek[] days)
    {
        var a = Check("Run", Frequency.Weekly);
        a.Schedule.DaysOfWeek = [.. days];
        return a;
    }

    [Fact]
    public void Done_is_full_missed_is_an_outline_and_planned_a_faint_one()
    {
        var run = Weekdays(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Friday);
        Entry[] entries = [On(run, Monday), On(run, Monday.AddDays(3))]; // Monday, and Thursday unplanned

        var days = ActivityWeek.Days(run, entries, Wednesday, Wednesday, DayOfWeek.Monday);

        Assert.Equal(
            [ActivityDayState.Done, ActivityDayState.Missed, ActivityDayState.Planned, ActivityDayState.Done, ActivityDayState.Planned, ActivityDayState.None, ActivityDayState.None],
            days.Select(d => d.State));
        Assert.Equal(Monday, days[0].Date);
    }

    [Fact]
    public void Some_of_the_times_of_a_day_is_partial()
    {
        var water = Check("Water", Frequency.Daily);
        water.Schedule.TimesPerDay = 4;

        var day = ActivityWeek.Day(water, [On(water, Monday), On(water, Monday)], Monday, Wednesday);

        Assert.Equal(ActivityDayState.Partial, day.State);
        Assert.Equal(0.5, day.Progress);
    }

    [Fact]
    public void Nothing_is_planned_before_the_start_or_for_an_anytime_activity()
    {
        var late = Check("Late", Frequency.Daily, start: Wednesday);
        Assert.Equal(ActivityDayState.None, ActivityWeek.Day(late, [], Monday, Wednesday).State);
        Assert.Equal(ActivityDayState.None, ActivityWeek.Day(Check("Anytime"), [], Monday, Wednesday).State);
    }

    [Theory]
    [InlineData(0, "Today")]
    [InlineData(1, "Thu")]
    [InlineData(6, "Tue")]
    [InlineData(7, "25 Nov")]
    public void The_status_is_the_next_planned_day(int daysAhead, string expected)
    {
        var run = Check("Run", Frequency.EveryNDays, start: Wednesday.AddDays(daysAhead));
        run.Schedule.Interval = 30;

        var status = ActivityWeek.Status(run, [], Wednesday);

        Assert.Equal(expected, status.Text(Wednesday));
    }

    [Fact]
    public void Done_today_shows_a_check_and_nothing_planned_shows_nothing()
    {
        var run = Check("Run", Frequency.Daily);
        var done = ActivityWeek.Status(run, [On(run, Wednesday)], Wednesday);
        Assert.True(done.DoneToday);
        Assert.Equal("✓", done.Text(Wednesday));
        Assert.Equal(Wednesday.AddDays(1), done.Next);

        Assert.Equal("", ActivityWeek.Status(Check("Anytime"), [], Wednesday).Text(Wednesday));
        run.Archived = true;
        Assert.Null(ActivityWeek.Status(run, [], Wednesday).Next);
    }

    [Fact]
    public void The_stats_count_the_times_per_period_the_streaks_and_the_goal()
    {
        var run = Check("Run", Frequency.Daily, start: Monday.AddDays(-20));
        run.Goal = new Goal { Target = 3, Period = GoalPeriod.Week };
        Entry[] entries = [On(run, Monday.AddDays(-20)), On(run, Monday.AddDays(-2)), On(run, Monday.AddDays(-1)), On(run, Monday), On(run, Wednesday), On(Check("Other"), Monday)];

        var stats = ActivityStats.Of(run, entries, Wednesday, DayOfWeek.Monday);

        Assert.Equal([2, 4, 5], stats.Periods.Select(p => p.Entries)); // week, November, lifetime
        Assert.Equal(1, stats.CurrentStreak); // Tuesday was missed
        Assert.Equal(3, stats.BestStreak);
        Assert.Equal(2, stats.Goal!.Current);
        Assert.Equal(3, stats.Goal.Target);
        Assert.Null(ActivityStats.Of(Check("Plain"), [], Wednesday, DayOfWeek.Monday).Goal);
    }

    [Fact]
    public async Task Moving_an_activity_reorders_its_group_only_and_is_saved()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        var store = EmptyStore();
        var sut = new TrackerService(store, time);
        await sut.EnsureLoadedAsync();
        var health = await sut.AddGroupAsync("Health");
        async Task<Activity> AddAsync(string name, Guid? group = null, bool tracker = false, bool archived = false)
        {
            var a = Check(name);
            a.GroupId = group;
            a.IsTracker = tracker;
            a.Archived = archived;
            await sut.SaveActivityAsync(a);
            return a;
        }

        var run = await AddAsync("Run", health.Id);
        await AddAsync("Cook");
        await AddAsync("Water", tracker: true);
        var swim = await AddAsync("Swim", health.Id);
        await AddAsync("Old", health.Id, archived: true);
        var yoga = await AddAsync("Yoga", health.Id);

        await sut.MoveActivityToAsync(yoga.Id, 0);
        Assert.Equal(["Yoga", "Cook", "Water", "Run", "Old", "Swim"], sut.Activities.Select(a => a.Name));

        await sut.MoveActivityToAsync(run.Id, 9); // past the end: last of its group
        Assert.Equal(["Yoga", "Swim", "Run"], sut.Activities.Where(a => a.GroupId == health.Id && !a.Archived).Select(a => a.Name));

        var changes = 0;
        sut.Changed += () => changes++;
        await sut.MoveActivityToAsync(swim.Id, 1); // where it is
        await sut.MoveActivityToAsync(sut.Activities.Single(a => a.IsTracker).Id, 0); // a tracker is not an activity here
        Assert.Equal(0, changes);

        var other = new TrackerService(new InMemoryTrackerStore(store.Json), time);
        await other.EnsureLoadedAsync();
        Assert.Equal(sut.Activities.Select(a => a.Id), other.Activities.Select(a => a.Id));
    }

    [Theory]
    [InlineData("?separate=1", "activities?view=stats&activity=all&separate=1")]
    [InlineData("", "activities?view=stats&activity=all")]
    [InlineData("?view=heatmap&date=2026-11-02&activity=tasks&range=2025&grid=hours&day=2026-11-03", "activities?view=stats&activity=tasks&range=2025&grid=hours")]
    [InlineData("?activity=&view=heatmap", "activities?view=stats&activity=all")]
    public void Old_heatmap_links_open_the_activities_stats(string query, string expected)
    {
        Assert.Equal(expected, ActivityLinks.HeatmapRedirect(query));
    }
}
