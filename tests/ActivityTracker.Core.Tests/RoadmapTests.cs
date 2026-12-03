using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Activity roadmaps (#38): tasks linked to an activity, in order, with progress.</summary>
public class RoadmapTests
{
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;
    private readonly Activity _music = Check("Music");

    public RoadmapTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
        _sut.EnsureLoadedAsync().GetAwaiter().GetResult();
        _sut.SaveActivityAsync(_music).GetAwaiter().GetResult();
    }

    private IReadOnlyList<string> Titles() => _sut.Roadmap(_music.Id).Select(t => t.Title).ToList();

    private async Task<TrackerService> ReloadAsync()
    {
        var reloaded = new TrackerService(_store, _time);
        await reloaded.EnsureLoadedAsync();
        return reloaded;
    }

    [Fact]
    public async Task The_roadmap_lists_the_linked_tasks_in_the_order_they_were_added()
    {
        await _sut.AddTaskAsync("Learn to read notes", TodoList.TodayId, activityId: _music.Id);
        await _sut.AddTaskAsync("Repair the car");
        await _sut.AddTaskAsync("Learn a partition", dueDate: Monday.AddDays(4), activityId: _music.Id);

        Assert.Equal(["Learn to read notes", "Learn a partition"], Titles());
        Assert.Equal(["Learn to read notes", "Learn a partition"], (await ReloadAsync()).Roadmap(_music.Id).Select(t => t.Title));
    }

    [Fact]
    public async Task Progress_counts_the_done_tasks_and_is_null_without_a_roadmap()
    {
        Assert.Null(Roadmap.Text(_sut.Tasks, _music.Id));

        var notes = await _sut.AddTaskAsync("Read notes", activityId: _music.Id);
        await _sut.AddTaskAsync("Partition", activityId: _music.Id);
        await _sut.AddTaskAsync("Concert", activityId: _music.Id);
        await _sut.SetTaskDoneAsync(notes.Id, true);

        Assert.Equal("1 / 3", Roadmap.Text(_sut.Tasks, _music.Id));
    }

    [Fact]
    public async Task Ticking_a_roadmap_task_does_not_log_the_activity()
    {
        var task = await _sut.AddTaskAsync("Learn a partition", TodoList.TodayId, activityId: _music.Id);

        await _sut.SetTaskDoneAsync(task.Id, true);

        Assert.Empty(_sut.Entries);
        Assert.Equal("1 / 1", Roadmap.Text(_sut.Tasks, _music.Id));
    }

    [Fact]
    public async Task Linking_puts_the_task_at_the_end_of_the_roadmap_and_null_unlinks_it()
    {
        var car = await _sut.AddTaskAsync("Buy a metronome");
        await _sut.AddTaskAsync("Read notes", activityId: _music.Id);

        await _sut.LinkTaskAsync(car.Id, _music.Id);
        Assert.Equal(["Read notes", "Buy a metronome"], Titles());

        await _sut.LinkTaskAsync(car.Id, null);
        Assert.Equal(["Read notes"], Titles());
        Assert.Null((await ReloadAsync()).GetTask(car.Id)!.ActivityId);
    }

    [Fact]
    public async Task Linking_needs_an_existing_activity()
    {
        var task = await _sut.AddTaskAsync("Read notes");
        var saves = _store.SaveCount;

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.LinkTaskAsync(task.Id, Guid.NewGuid()));
        Assert.Null(task.ActivityId);
        Assert.Equal(saves, _store.SaveCount);
    }

    [Fact]
    public async Task Roadmap_tasks_move_among_themselves_and_other_tasks_keep_their_place()
    {
        await _sut.AddTaskAsync("A", activityId: _music.Id);
        await _sut.AddTaskAsync("Car");
        var b = await _sut.AddTaskAsync("B", activityId: _music.Id);
        await _sut.AddTaskAsync("Window");
        await _sut.AddTaskAsync("C", activityId: _music.Id);

        await _sut.MoveRoadmapTaskAsync(b.Id, -1);
        Assert.Equal(["B", "A", "C"], Titles());
        Assert.Equal(["B", "Car", "A", "Window", "C"], _sut.Tasks.Select(t => t.Title));

        await _sut.MoveRoadmapTaskAsync(b.Id, 5);
        Assert.Equal(["A", "C", "B"], Titles());
        Assert.Equal(["A", "C", "B"], (await ReloadAsync()).Roadmap(_music.Id).Select(t => t.Title));
    }

    [Fact]
    public async Task Moving_past_the_ends_or_an_unlinked_task_changes_nothing()
    {
        var a = await _sut.AddTaskAsync("A", activityId: _music.Id);
        var car = await _sut.AddTaskAsync("Car");
        var saves = _store.SaveCount;

        await _sut.MoveRoadmapTaskAsync(a.Id, -1);
        await _sut.MoveRoadmapTaskAsync(a.Id, 1);
        await _sut.MoveRoadmapTaskAsync(car.Id, 1);

        Assert.Equal(saves, _store.SaveCount);
    }

    [Fact]
    public async Task A_deleted_task_comes_back_at_its_place_in_the_roadmap()
    {
        await _sut.AddTaskAsync("A", activityId: _music.Id);
        var b = await _sut.AddTaskAsync("B", activityId: _music.Id);
        await _sut.AddTaskAsync("C", activityId: _music.Id);

        var index = await _sut.DeleteTaskAsync(b.Id);
        Assert.Equal(["A", "C"], Titles());

        await _sut.RestoreTaskAsync(b, index);
        await _sut.RestoreTaskAsync(b, index); // already back: no duplicate
        Assert.Equal(["A", "B", "C"], Titles());
    }

    [Fact]
    public async Task A_task_restored_after_its_activity_was_deleted_comes_back_unlinked()
    {
        var task = await _sut.AddTaskAsync("Read notes", activityId: _music.Id);
        var index = await _sut.DeleteTaskAsync(task.Id);
        await _sut.DeleteActivityAsync(_music.Id);

        await _sut.RestoreTaskAsync(task, index);

        Assert.Null(_sut.GetTask(task.Id)!.ActivityId);
    }

    [Fact]
    public async Task Archiving_the_activity_keeps_its_roadmap()
    {
        await _sut.AddTaskAsync("Read notes", TodoList.TodayId, activityId: _music.Id);

        await _sut.SetArchivedAsync(_music.Id, true);

        Assert.Equal(["Read notes"], Titles());
        Assert.Equal(_music.Id, Assert.Single(_sut.TodoItems(TodoList.TodayId)).ActivityId);
    }

    [Fact]
    public void Tags_say_when_each_open_step_is_to_be_done()
    {
        TaskItem Task(bool inToday = false, DateOnly? due = null, bool done = false) => new()
        {
            Title = "x", ListId = inToday ? TodoList.TodayId : TodoList.BacklogId, DueDate = due,
            DoneAt = done ? Monday.ToDateTime(TimeOnly.MinValue) : null,
        };

        Assert.Equal("today", Roadmap.Tag(Task(inToday: true), Monday));
        Assert.Equal("overdue, was due yesterday", Roadmap.Tag(Task(due: Monday.AddDays(-1)), Monday));
        Assert.Equal("due today", Roadmap.Tag(Task(due: Monday), Monday));
        Assert.Equal("due Fri 20 Nov", Roadmap.Tag(Task(due: Monday.AddDays(4)), Monday));
        Assert.Null(Roadmap.Tag(Task(), Monday));
        Assert.Null(Roadmap.Tag(Task(inToday: true, done: true), Monday));
    }

    [Fact]
    public async Task The_link_needs_no_schema_change_and_travels_in_backups()
    {
        await _sut.AddTaskAsync("Read notes", activityId: _music.Id);
        var backup = _sut.Export();

        await _sut.ClearAsync();
        await _sut.ImportAsync(backup);

        Assert.Equal(["Read notes"], Titles());
    }
}
