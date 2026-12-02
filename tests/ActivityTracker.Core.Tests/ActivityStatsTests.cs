using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The Activities tab (#119, #124): the stats card, the order of the list and old heatmap links.</summary>
public class ActivityStatsTests
{
    private static readonly DateOnly Wednesday = Monday.AddDays(2);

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
    public async Task Moving_an_activity_reorders_the_active_activities_only_and_is_saved()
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
        await AddAsync("Old", archived: true);
        var yoga = await AddAsync("Yoga");

        // Groups are not shown any more (#124): one list, whatever the group.
        await sut.MoveActivityToAsync(yoga.Id, 1);
        Assert.Equal(["Run", "Yoga", "Water", "Cook", "Old", "Swim"], sut.Activities.Select(a => a.Name));

        await sut.MoveActivityToAsync(run.Id, 9); // past the end: last
        Assert.Equal(["Yoga", "Cook", "Swim", "Run"], sut.Activities.Where(a => !a.IsTracker && !a.Archived).Select(a => a.Name));

        var changes = 0;
        sut.Changed += () => changes++;
        await sut.MoveActivityToAsync(swim.Id, 2); // where it is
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
