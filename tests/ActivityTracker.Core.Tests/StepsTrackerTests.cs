using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The Steps tracker (#193): fed by the phone's step counter, with two goals.</summary>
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
    public void The_template_is_a_steps_tracker_with_two_goals()
    {
        var steps = ActivityTemplates.Create("steps", new DateOnly(2026, 11, 16));

        Assert.True(steps is { IsTracker: true, IsSteps: true, Kind: ActivityKind.Quantity, DailyGoal: 6000, DailyStretchGoal: 10000 });
        Assert.Contains("steps", ActivityTemplates.TrackerKeys); // not among the activities' templates
        Assert.Contains("steps", ActivityTemplates.SpecialKeys);
        Assert.Empty(ActivityValidator.Validate(steps));
        Assert.Contains("The second goal must be above the first one.",
            ActivityValidator.Validate(TrackerJson(steps, s => s.DailyStretchGoal = 6000)));
    }

    [Fact]
    public async Task Steps_add_up_in_a_single_entry_a_day_toward_both_goals()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        var sut = new TrackerService(EmptyStore(), time);
        await sut.EnsureLoadedAsync();
        var steps = ActivityTemplates.Create("steps", sut.Today);
        await sut.SaveActivityAsync(steps);

        await sut.AddStepsAsync(steps.Id, 0);
        Assert.True(sut.TrackerValueOn(steps, sut.Today).IsEmpty);

        await sut.AddStepsAsync(steps.Id, 4000);
        await sut.AddStepsAsync(steps.Id, 2500);
        var value = sut.TrackerValueOn(steps, sut.Today);
        Assert.Single(sut.EntriesOn(sut.Today, steps.Id));
        Assert.Equal((6500, true, false), (value.Total, value.GoalReached, value.StretchReached));

        await sut.AddStepsAsync(steps.Id, 3500);
        Assert.True(sut.TrackerValueOn(steps, sut.Today).StretchReached);

        time.Advance(TimeSpan.FromDays(1));
        await sut.AddStepsAsync(steps.Id, 100);
        Assert.Equal(100, sut.TrackerValueOn(steps, sut.Today).Total); // a new day, a new entry
        await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.AddStepsAsync(Guid.NewGuid(), 10));
    }

    private static Activity TrackerJson(Activity activity, Action<Activity> change)
    {
        var copy = Persistence.TrackerJson.Clone(activity);
        change(copy);
        return copy;
    }
}
