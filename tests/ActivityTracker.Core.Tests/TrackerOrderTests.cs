using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Trackers reordered by drag and drop in the Track tab (#111).</summary>
public class TrackerOrderTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly TrackerService _sut;

    public TrackerOrderTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
    }

    private async Task<Activity> AddAsync(Activity activity, bool tracker = true)
    {
        await _sut.EnsureLoadedAsync();
        activity.IsTracker = tracker;
        await _sut.SaveActivityAsync(activity);
        return activity;
    }

    [Theory]
    [InlineData(0, 2, "BCA")]
    [InlineData(2, 0, "CAB")]
    [InlineData(1, 1, "ABC")]
    [InlineData(0, 9, "BCA")] // past the end: last
    [InlineData(2, -3, "CAB")] // before the start: first
    [InlineData(5, 0, "ABC")] // nothing there: unchanged
    public void Move_puts_the_item_at_its_new_index(int from, int to, string expected)
    {
        Assert.Equal(expected, string.Concat(TrackerOrder.Move(['A', 'B', 'C'], from, to)));
    }

    [Fact]
    public void Reorder_moves_only_the_active_trackers_and_keeps_the_others_in_place()
    {
        Activity Tracker(string name, bool archived = false) => new() { Name = name, IsTracker = true, Archived = archived };
        var a = Tracker("A");
        var sport = new Activity { Name = "Sport" };
        var old = Tracker("Old", archived: true);
        var b = Tracker("B");
        var c = Tracker("C");

        var result = TrackerOrder.Reorder([a, sport, old, b, c], c.Id, 0);

        Assert.Equal(["C", "Sport", "Old", "A", "B"], result.Select(x => x.Name));
        Assert.Same(TrackerOrder.Reorder([a, old], old.Id, 0)[0], a); // an inactive tracker does not move
    }

    [Fact]
    public async Task Moving_a_tracker_saves_the_order_for_today_too()
    {
        var water = await AddAsync(Quantity("Water", "glasses"));
        var mood = await AddAsync(Mood());
        await AddAsync(Check("Sport"), tracker: false);
        var vitamins = await AddAsync(Check("Vitamins"));

        await _sut.MoveTrackerAsync(vitamins.Id, 0);

        Assert.Equal(["Vitamins", "Water", "Mood"], _sut.Trackers().Select(t => t.Name));
        Assert.Equal(["Vitamins", "Water", "Mood", "Sport"], _sut.AllTrackers().Concat(_sut.Activities.Where(x => !x.IsTracker)).Select(x => x.Name));

        await _sut.MoveTrackerAsync(water.Id, 2);
        Assert.Equal(["Vitamins", "Mood", "Water"], _sut.Trackers().Select(t => t.Name));

        // Saved: a new service reading the same store gets the same order.
        var other = new TrackerService(new InMemoryTrackerStore(_store.Json), _time);
        await other.EnsureLoadedAsync();
        Assert.Equal([vitamins.Id, mood.Id, water.Id], other.Trackers().Select(t => t.Id));
    }

    [Fact]
    public async Task Dropping_a_tracker_where_it_was_saves_nothing()
    {
        var water = await AddAsync(Quantity("Water", "glasses"));
        await AddAsync(Mood());
        var changes = 0;
        _sut.Changed += () => changes++;

        await _sut.MoveTrackerAsync(water.Id, 0);
        await _sut.MoveTrackerAsync(Guid.NewGuid(), 1);

        Assert.Equal(0, changes);
    }
}
