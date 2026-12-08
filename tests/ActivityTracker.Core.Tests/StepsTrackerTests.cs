using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The Steps activity (#193, an activity since #198): fed by the phone's step counter, with two targets.</summary>
public class StepsTrackerTests
{
    private static readonly DateTimeOffset Boot = new(2026, 11, 16, 7, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Steps_count_from_the_last_reading_and_again_from_zero_after_a_restart()
    {
        var first = new StepReading(1200, Boot);

        Assert.Equal(0, StepCounting.Since(null, first)); // counting starts now
        Assert.Equal(800, StepCounting.Since(first, new StepReading(2000, Boot.AddSeconds(30)))); // same start, give or take
        Assert.Equal(300, StepCounting.Since(first, new StepReading(300, Boot.AddHours(5)))); // the phone restarted
        Assert.Equal(300, StepCounting.Since(first, new StepReading(300, Boot))); // the counter went back: restarted too
        Assert.Equal(5000, StepCounting.Since(first, new StepReading(5000, Boot.AddHours(5)))); // restarted and walked more
    }

    [Fact]
    public void The_template_is_a_daily_activity_with_two_targets()
    {
        var steps = ActivityTemplates.Create("steps", new DateOnly(2026, 11, 16));

        Assert.True(steps is { IsTracker: false, IsSteps: true, Kind: ActivityKind.Quantity, Unit: "steps" });
        Assert.Equal(Frequency.Daily, steps.Schedule.Frequency);
        Assert.True(steps.Goal is { Period: GoalPeriod.Day, Metric: GoalMetric.Sum, Target: 6000, Stretch: 10000 });
        Assert.DoesNotContain("steps", ActivityTemplates.TrackerKeys);
        Assert.Contains("steps", ActivityTemplates.SpecialKeys);
        Assert.Empty(ActivityValidator.Validate(steps));

        var wrong = TrackerJson.Clone(steps);
        wrong.Goal!.Stretch = 6000;
        Assert.Contains("The second target must be above the first one.", ActivityValidator.Validate(wrong));
    }

    [Fact]
    public async Task Steps_add_up_in_a_single_entry_a_day_and_are_done_at_the_target()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        var sut = new TrackerService(EmptyStore(), time);
        await sut.EnsureLoadedAsync();
        var steps = ActivityTemplates.Create("steps", sut.Today);
        await sut.SaveActivityAsync(steps);

        await sut.AddStepsAsync(steps.Id, 0);
        Assert.Empty(sut.EntriesOn(sut.Today, steps.Id));

        await sut.AddStepsAsync(steps.Id, 4000);
        Assert.False(sut.ProgressOn(steps, sut.Today).IsDone); // an entry, but not 6,000 steps yet
        await sut.AddStepsAsync(steps.Id, 2500);
        Assert.Single(sut.EntriesOn(sut.Today, steps.Id));
        Assert.Equal(6500, sut.TotalOn(steps, sut.Today));
        Assert.True(sut.ProgressOn(steps, sut.Today).IsDone);

        var progress = GoalCalculator.Progress(steps, sut.Entries, sut.Today, sut.FirstDayOfWeek)!;
        Assert.Equal((6500d, 10000d), (progress.Current, progress.Then(steps.Goal!.Stretch).Target)); // on toward 10,000
        Assert.Equal(6000, (progress with { Current = 100 }).Then(10000).Target); // under the first target: stays on it

        time.Advance(TimeSpan.FromDays(1));
        await sut.AddStepsAsync(steps.Id, 100);
        Assert.Equal(100, sut.TotalOn(steps, sut.Today)); // a new day, a new entry
        await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.AddStepsAsync(Guid.NewGuid(), 10));
    }

    [Fact]
    public void A_steps_tracker_of_v1_20_becomes_the_steps_activity()
    {
        var tracker = new Activity
        {
            Name = "Steps", Icon = "👟", Kind = ActivityKind.Quantity, IsTracker = true, Source = Activity.StepsSource, DailyGoal = 7000,
        };
        var data = new TrackerData { Activities = [tracker] };
        data.Upgrades.AddRange(TrackerUpgrades.Keys.Where(k => k != TrackerUpgrades.StepsActivity));

        TrackerUpgrades.Apply(data);

        Assert.True(tracker is { IsTracker: false, Unit: "steps", DailyGoal: null });
        Assert.Equal(Frequency.Daily, tracker.Schedule.Frequency);
        Assert.True(tracker.Goal is { Period: GoalPeriod.Day, Metric: GoalMetric.Sum, Target: 7000, Stretch: 10000 });
    }
}
