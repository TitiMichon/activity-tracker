using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

public class TrackerRowTests
{
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public TrackerRowTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
    }

    private async Task<Activity> AddAsync(Activity activity)
    {
        await _sut.EnsureLoadedAsync();
        activity.IsTracker = true;
        await _sut.SaveActivityAsync(activity);
        return activity;
    }

    private static Activity Mood() => ActivityTemplates.Create("mood", Monday.AddDays(-30));

    private string[] Levels(Activity a) => [.. _sut.EntriesOn(_sut.Today, a.Id).Select(e => e.OptionId!)];

    [Fact]
    public async Task Only_active_trackers_in_their_order()
    {
        var water = await AddAsync(Quantity("Water", "glasses"));
        var mood = await AddAsync(Mood());
        await _sut.SaveActivityAsync(Check("Sport"));
        var old = await AddAsync(Check("Old"));
        await _sut.SetArchivedAsync(old.Id, true);
        await _sut.MoveActivityAsync(mood.Id, -1);

        Assert.Equal(["Mood", "Water"], _sut.Trackers().Select(a => a.Name));
        var reloaded = new TrackerService(_store, _time);
        await reloaded.EnsureLoadedAsync();
        Assert.True(reloaded.GetActivity(water.Id)!.IsTracker);
    }

    [Fact]
    public async Task Tapping_a_scale_cycles_its_levels_with_one_entry_for_the_day()
    {
        var mood = await AddAsync(Mood());

        await _sut.StepTrackerAsync(mood.Id, +1, wrap: true);
        Assert.Equal(["awful"], Levels(mood));
        await _sut.StepTrackerAsync(mood.Id, +1, wrap: true);
        Assert.Equal(["bad"], Levels(mood));
        Assert.Equal("bad", _sut.TrackerValueOn(mood, _sut.Today).Level!.Id);

        for (var i = 0; i < 3; i++)
        {
            await _sut.StepTrackerAsync(mood.Id, +1, wrap: true);
        }

        Assert.Equal(["great"], Levels(mood));
        await _sut.StepTrackerAsync(mood.Id, +1, wrap: true);
        Assert.Empty(Levels(mood));
        Assert.True(_sut.TrackerValueOn(mood, _sut.Today).IsEmpty);
    }

    [Fact]
    public async Task Plus_stops_at_the_top_and_minus_clears_below_the_first_level()
    {
        var mood = await AddAsync(Mood());
        await _sut.LogAsync(mood.Id, optionId: "good", at: _sut.Now.AddHours(-2));
        await _sut.LogAsync(mood.Id, optionId: "great", at: _sut.Now.AddHours(-1));

        await _sut.StepTrackerAsync(mood.Id, +1);
        Assert.Equal(["good", "great"], Levels(mood)); // unchanged at the top

        await _sut.StepTrackerAsync(mood.Id, -1);
        Assert.Equal(["good"], Levels(mood)); // one entry left

        await _sut.StepTrackerAsync(mood.Id, -1);
        await _sut.StepTrackerAsync(mood.Id, -1);
        await _sut.StepTrackerAsync(mood.Id, -1);
        Assert.Equal(["awful"], Levels(mood));
        await _sut.StepTrackerAsync(mood.Id, -1);
        Assert.Empty(Levels(mood));
        await _sut.StepTrackerAsync(mood.Id, -1);
        Assert.Empty(Levels(mood));
    }

    [Fact]
    public async Task Counters_add_the_default_value_and_remove_the_last_entry()
    {
        var water = Quantity("Water", "glasses");
        water.DefaultValue = 2;
        water.Goal = new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Sum, Target = 8 };
        await AddAsync(water);
        var smoke = await AddAsync(Check("Cigarettes"));

        await _sut.StepTrackerAsync(water.Id, +1);
        await _sut.StepTrackerAsync(water.Id, +1);
        await _sut.StepTrackerAsync(smoke.Id, +1);
        Assert.Equal(new TrackerValue(null, 4, 8), _sut.TrackerValueOn(water, _sut.Today));
        Assert.Equal(1, _sut.TrackerValueOn(smoke, _sut.Today).Total);

        await _sut.StepTrackerAsync(water.Id, -1);
        await _sut.StepTrackerAsync(smoke.Id, -1);
        await _sut.StepTrackerAsync(smoke.Id, -1);
        Assert.Equal(2, _sut.TrackerValueOn(water, _sut.Today).Total);
        Assert.True(_sut.TrackerValueOn(smoke, _sut.Today).IsEmpty);
    }

    [Fact]
    public async Task Yesterday_is_left_alone()
    {
        var mood = await AddAsync(Mood());
        var yesterday = await _sut.LogAsync(mood.Id, optionId: "ok", at: _sut.Now.AddDays(-1));

        await _sut.StepTrackerAsync(mood.Id, -1);
        await _sut.StepTrackerAsync(mood.Id, +1);

        Assert.Equal(["awful"], Levels(mood));
        Assert.Contains(_sut.Entries, e => e.Id == yesterday.Id && e.OptionId == "ok");
    }
}
