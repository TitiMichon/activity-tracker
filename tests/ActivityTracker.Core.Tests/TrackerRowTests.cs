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
    public async Task Inactive_trackers_leave_today_and_come_last_in_the_track_tab()
    {
        var water = await AddAsync(Quantity("Water", "glasses"));
        var mood = await AddAsync(Mood());
        var coffee = await AddAsync(Check("Coffee"));
        await _sut.SaveActivityAsync(Check("Sport"));

        await _sut.SetTrackerActiveAsync(water.Id, false);

        Assert.Equal(["Mood", "Coffee"], _sut.Trackers().Select(a => a.Name));
        Assert.Equal(["Mood", "Coffee", "Water"], _sut.AllTrackers().Select(a => a.Name));
        Assert.True(water.Archived);

        await _sut.SetTrackerActiveAsync(water.Id, true);
        Assert.Equal(["Water", "Mood", "Coffee"], _sut.Trackers().Select(a => a.Name));
        Assert.Equal(coffee.Id, _sut.AllTrackers()[^1].Id);
        Assert.Equal(mood.Id, _sut.AllTrackers()[1].Id);
    }

    [Fact]
    public void Trackers_are_edited_in_the_track_tab_and_activities_in_activities()
    {
        var tracker = Check("Water");
        tracker.IsTracker = true;
        var activity = Check("Sport");

        Assert.Equal($"track/{tracker.Id}", ActivityLinks.Editor(tracker));
        Assert.Equal($"track/{tracker.Id}?from=today", ActivityLinks.Editor(tracker, "today"));
        Assert.Equal($"activities/{activity.Id}", ActivityLinks.Editor(activity));
        Assert.Equal("track/new", ActivityLinks.NewTracker());
        Assert.Equal("track/new?from=today", ActivityLinks.NewTracker("today"));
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
    public async Task A_tap_toggles_a_check_tracker_with_one_entry_a_day_at_most()
    {
        var stretch = await AddAsync(Check("Stretch"));

        await _sut.StepTrackerAsync(stretch.Id, +1, wrap: true);
        Assert.Single(_sut.EntriesOn(_sut.Today, stretch.Id));

        await _sut.StepTrackerAsync(stretch.Id, +1, wrap: true);
        Assert.Empty(_sut.EntriesOn(_sut.Today, stretch.Id));

        await _sut.StepTrackerAsync(stretch.Id, +1, wrap: true);
        Assert.Equal(1, _sut.TrackerValueOn(stretch, _sut.Today).Total);
    }

    [Fact]
    public async Task Plus_checks_and_minus_unchecks_a_check_tracker()
    {
        var stretch = await AddAsync(Check("Stretch"));
        await _sut.LogAsync(stretch.Id, at: _sut.Now.AddHours(-1)); // two entries from before the toggle
        await _sut.LogAsync(stretch.Id);

        await _sut.StepTrackerAsync(stretch.Id, +1);
        Assert.Equal(2, _sut.EntriesOn(_sut.Today, stretch.Id).Count()); // + keeps it checked

        await _sut.StepTrackerAsync(stretch.Id, -1);
        Assert.Empty(_sut.EntriesOn(_sut.Today, stretch.Id)); // − clears the day

        await _sut.StepTrackerAsync(stretch.Id, +1);
        await _sut.StepTrackerAsync(stretch.Id, +1);
        Assert.Single(_sut.EntriesOn(_sut.Today, stretch.Id));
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
