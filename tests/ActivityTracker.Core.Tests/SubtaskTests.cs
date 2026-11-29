using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;

namespace ActivityTracker.Core.Tests;

public class SubtaskTests
{
    private readonly InMemoryTrackerStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public SubtaskTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
        _sut.EnsureLoadedAsync().GetAwaiter().GetResult();
    }

    private async Task<TaskItem> CleanupAsync(params string[] steps)
    {
        var task = await _sut.AddTaskAsync("Cleanup");
        foreach (var step in steps)
        {
            await _sut.AddSubtaskAsync(task.Id, step);
        }

        return task;
    }

    private static Guid[] Ids(TaskItem task) => task.Subtasks.Select(s => s.Id).ToArray();

    [Fact]
    public async Task Added_subtasks_are_trimmed_kept_in_order_and_persisted()
    {
        var task = await CleanupAsync(" Windows ", "Floor");

        var reloaded = new TrackerService(_store, _time);
        await reloaded.EnsureLoadedAsync();
        Assert.Equal(["Windows", "Floor"], reloaded.GetTask(task.Id)!.Subtasks.Select(s => s.Title));
        Assert.Equal("0/2", SubtaskProgress.Text(task));
    }

    [Fact]
    public async Task A_simple_task_has_no_progress()
    {
        var task = await _sut.AddTaskAsync("Repair the car");

        Assert.Null(SubtaskProgress.Text(task));
        Assert.False(SubtaskProgress.AllDone(task));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task A_subtask_needs_a_title(string title)
    {
        var task = await CleanupAsync("Windows");
        var saves = _store.SaveCount;

        await Assert.ThrowsAsync<ArgumentException>(() => _sut.AddSubtaskAsync(task.Id, title));
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.RenameSubtaskAsync(task.Id, task.Subtasks[0].Id, title));
        Assert.Equal(saves, _store.SaveCount);
    }

    [Fact]
    public async Task A_task_has_at_most_the_maximum_number_of_subtasks()
    {
        var task = await CleanupAsync();
        for (var i = 0; i < TaskItem.MaxSubtasks; i++)
        {
            await _sut.AddSubtaskAsync(task.Id, $"Step {i}");
        }

        await Assert.ThrowsAsync<ArgumentException>(() => _sut.AddSubtaskAsync(task.Id, "One more"));
    }

    [Fact]
    public async Task Ticking_every_subtask_ticks_the_task_and_unticking_one_reopens_it()
    {
        var task = await CleanupAsync("Windows", "Floor");
        var (windows, floor) = (task.Subtasks[0].Id, task.Subtasks[1].Id);

        await _sut.SetSubtaskDoneAsync(task.Id, windows, true);
        Assert.Equal("1/2", SubtaskProgress.Text(task));
        Assert.False(task.IsDone);

        await _sut.SetSubtaskDoneAsync(task.Id, floor, true);
        Assert.Equal(_sut.Now, task.DoneAt);

        await _sut.SetSubtaskDoneAsync(task.Id, windows, false);
        Assert.False(task.IsDone);
    }

    [Fact]
    public async Task Ticking_every_subtask_can_be_turned_off_per_task()
    {
        var task = await CleanupAsync("Windows");
        await _sut.SetKeepOpenWhenSubtasksDoneAsync(task.Id, true);

        await _sut.SetSubtaskDoneAsync(task.Id, task.Subtasks[0].Id, true);
        Assert.False(task.IsDone);

        await _sut.SetTaskDoneAsync(task.Id, true);
        await _sut.SetSubtaskDoneAsync(task.Id, task.Subtasks[0].Id, false);
        Assert.True(task.IsDone); // unticking does not reopen it either

        await _sut.SetSubtaskDoneAsync(task.Id, task.Subtasks[0].Id, true);
        await _sut.SetTaskDoneAsync(task.Id, false);
        await _sut.SetKeepOpenWhenSubtasksDoneAsync(task.Id, false);
        Assert.True(task.IsDone); // turned back on with every step done
    }

    [Fact]
    public async Task The_setting_is_only_written_when_turned_off()
    {
        var task = await CleanupAsync("Windows");
        Assert.DoesNotContain("keepOpenWhenSubtasksDone", _sut.Export());

        await _sut.SetKeepOpenWhenSubtasksDoneAsync(task.Id, true);
        Assert.Contains("\"keepOpenWhenSubtasksDone\":true", _sut.Export());
        Assert.True(Assert.Single(TrackerJson.Deserialize(_sut.Export()).Tasks).KeepOpenWhenSubtasksDone);
    }

    [Fact]
    public async Task Ticking_the_task_by_hand_keeps_the_subtasks_and_a_later_step_does_not_reopen_it()
    {
        var task = await CleanupAsync("Windows", "Floor");

        await _sut.SetTaskDoneAsync(task.Id, true);
        await _sut.SetSubtaskDoneAsync(task.Id, task.Subtasks[0].Id, true);

        Assert.True(task.IsDone);
        Assert.Equal("1/2", SubtaskProgress.Text(task));
    }

    [Fact]
    public async Task Deleting_the_last_open_subtask_ticks_the_task_and_undo_reopens_it()
    {
        var task = await CleanupAsync("Windows", "Floor");
        await _sut.SetSubtaskDoneAsync(task.Id, task.Subtasks[0].Id, true);
        var floor = task.Subtasks[1];

        await _sut.DeleteSubtaskAsync(task.Id, floor.Id);
        Assert.True(task.IsDone);
        Assert.Equal("1/1", SubtaskProgress.Text(task));

        await _sut.RestoreSubtaskAsync(task.Id, floor, 1);
        Assert.False(task.IsDone);
        Assert.Equal(["Windows", "Floor"], task.Subtasks.Select(s => s.Title));

        await _sut.RestoreSubtaskAsync(task.Id, floor, 0); // already back: nothing changes
        Assert.Equal(2, task.Subtasks.Count);
    }

    [Fact]
    public async Task Deleting_every_subtask_makes_a_simple_task_again()
    {
        var task = await CleanupAsync("Windows");

        await _sut.DeleteSubtaskAsync(task.Id, task.Subtasks[0].Id);

        Assert.Empty(task.Subtasks);
        Assert.False(task.IsDone);
    }

    [Fact]
    public async Task Subtasks_are_renamed_and_moved_within_the_list()
    {
        var task = await CleanupAsync("Windows", "Floor", "Dust");
        var (windows, floor, dust) = (task.Subtasks[0].Id, task.Subtasks[1].Id, task.Subtasks[2].Id);

        await _sut.RenameSubtaskAsync(task.Id, floor, " Mop the floor ");
        await _sut.MoveSubtaskAsync(task.Id, dust, -1);
        Assert.Equal([windows, dust, floor], Ids(task));
        Assert.Equal("Mop the floor", task.Subtasks[2].Title);

        await _sut.MoveSubtaskAsync(task.Id, windows, -1); // already first
        await _sut.MoveSubtaskAsync(task.Id, windows, 5); // clamped to the end
        Assert.Equal([dust, floor, windows], Ids(task));
    }

    [Fact]
    public async Task Moving_to_the_same_place_saves_nothing()
    {
        var task = await CleanupAsync("Windows", "Floor");
        var saves = _store.SaveCount;

        await _sut.MoveSubtaskAsync(task.Id, task.Subtasks[0].Id, -1);

        Assert.Equal(saves, _store.SaveCount);
    }

    [Fact]
    public async Task Untick_all_reuses_the_list()
    {
        var task = await CleanupAsync("Milk", "Bread");
        foreach (var id in Ids(task))
        {
            await _sut.SetSubtaskDoneAsync(task.Id, id, true);
        }

        Assert.True(task.IsDone);

        await _sut.UntickAllSubtasksAsync(task.Id);

        Assert.False(task.IsDone);
        Assert.All(task.Subtasks, s => Assert.False(s.Done));
        Assert.Equal("0/2", SubtaskProgress.Text(task));
    }

    [Fact]
    public async Task Unknown_subtask_throws()
    {
        var task = await CleanupAsync("Windows");

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.SetSubtaskDoneAsync(task.Id, Guid.NewGuid(), true));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.DeleteSubtaskAsync(task.Id, Guid.NewGuid()));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.AddSubtaskAsync(Guid.NewGuid(), "Step"));
    }
}
