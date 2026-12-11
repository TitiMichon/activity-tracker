using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The to-do lists of the Todo tab (#129).</summary>
public class TodoListTests
{
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public TodoListTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
        _sut.EnsureLoadedAsync().GetAwaiter().GetResult();
    }

    private async Task<TrackerService> ReloadAsync()
    {
        var reloaded = new TrackerService(_store, _time);
        await reloaded.EnsureLoadedAsync();
        return reloaded;
    }

    private IEnumerable<string> Titles(Guid listId) => _sut.TodoItems(listId).Select(t => t.Title);

    [Fact]
    public async Task Today_and_backlog_come_first_then_the_lists_in_the_order_they_were_made()
    {
        await _sut.CreateListAsync(" Holiday ");
        await _sut.CreateListAsync("Groceries");

        Assert.Equal(["Today", "Backlog", "Holiday", "Groceries"], _sut.TodoLists.Select(l => l.Name));
        Assert.Equal(["Today", "Backlog", "Holiday", "Groceries"], (await ReloadAsync()).TodoLists.Select(l => l.Name));
    }

    [Fact]
    public async Task Names_are_checked_and_today_and_backlog_cannot_be_renamed_or_deleted()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.CreateListAsync("  "));
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.CreateListAsync(new string('x', TodoList.MaxNameLength + 1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.RenameListAsync(TodoList.TodayId, "Now"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.DeleteListAsync(TodoList.BacklogId));

        var list = await _sut.CreateListAsync("Holiday");
        await _sut.RenameListAsync(list.Id, "Summer holiday");
        Assert.Equal("Summer holiday", _sut.GetList(list.Id)!.Name);
    }

    [Fact]
    public async Task Items_are_added_to_their_list_backlog_by_default()
    {
        var holiday = await _sut.CreateListAsync("Holiday");

        await _sut.AddTaskAsync("Passport", holiday.Id);
        await _sut.AddTaskAsync("Call the bank", TodoList.TodayId);
        await _sut.AddTaskAsync("Repair the car");

        Assert.Equal(["Passport"], Titles(holiday.Id));
        Assert.Equal(["Call the bank"], Titles(TodoList.TodayId));
        Assert.Equal(["Repair the car"], Titles(TodoList.BacklogId));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.AddTaskAsync("Lost", Guid.NewGuid()));
    }

    [Fact]
    public async Task A_list_shows_new_items_on_top_and_checked_ones_at_the_bottom()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        var passport = await _sut.AddTaskAsync("Passport", holiday.Id);
        var sunscreen = await _sut.AddTaskAsync("Sunscreen", holiday.Id);
        Assert.Equal(["Sunscreen", "Passport"], Titles(holiday.Id));

        await _sut.SetTaskDoneAsync(sunscreen.Id, true);
        _time.Advance(TimeSpan.FromMinutes(1));
        await _sut.SetTaskDoneAsync(passport.Id, true);
        await _sut.AddTaskAsync("Towel", holiday.Id);
        _time.Advance(TimeSpan.FromDays(3));

        Assert.Equal(["Towel", "Sunscreen", "Passport"], Titles(holiday.Id)); // checked ones kept, in the order checked

        await _sut.SetTaskDoneAsync(passport.Id, false);
        Assert.Equal(["Towel", "Passport", "Sunscreen"], Titles(holiday.Id));
    }

    [Fact]
    public async Task A_view_in_today_is_the_same_item_so_checking_it_there_checks_it_in_its_list()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        var passport = await _sut.AddTaskAsync("Passport", holiday.Id);

        await _sut.SetTasksViewAsync([passport.Id], TodoList.TodayId);
        Assert.Equal(["Passport"], Titles(TodoList.TodayId));
        Assert.Equal(["Passport"], Titles(holiday.Id));

        await _sut.SetTaskDoneAsync(passport.Id, true);
        Assert.True(_sut.TodoItems(holiday.Id).Single().IsDone);

        await _sut.SetTasksViewAsync([passport.Id], TodoList.BacklogId);
        Assert.Empty(Titles(TodoList.TodayId)); // checked: not in Backlog either
        await _sut.SetTaskDoneAsync(passport.Id, false);
        Assert.Equal(["Passport"], Titles(TodoList.BacklogId));

        await Assert.ThrowsAsync<ArgumentException>(() => _sut.SetTasksViewAsync([passport.Id], holiday.Id));
    }

    [Fact]
    public async Task A_date_brings_an_item_into_today_from_that_day()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        var visa = await _sut.AddTaskAsync("Visa", holiday.Id);

        await _sut.SetTasksDueDateAsync([visa.Id], Monday.AddDays(2));
        Assert.Empty(Titles(TodoList.TodayId));

        _time.Advance(TimeSpan.FromDays(2));
        Assert.Equal(["Visa"], Titles(TodoList.TodayId));
        _time.Advance(TimeSpan.FromDays(1));
        Assert.Equal(TaskTiming.Overdue, TodayTasks.TimingOf(_sut.GetTask(visa.Id)!, _sut.Today));
        Assert.Equal(["Visa"], Titles(TodoList.TodayId));
    }

    [Fact]
    public async Task Swiping_moves_between_today_and_backlog_and_can_be_undone()
    {
        var car = await _sut.AddTaskAsync("Repair the car", TodoList.TodayId);
        var holiday = await _sut.CreateListAsync("Holiday");
        var visa = await _sut.AddTaskAsync("Visa", holiday.Id, dueDate: Monday);

        await _sut.SendToBacklogAsync(car.Id);
        await _sut.SendToBacklogAsync(visa.Id);

        Assert.Empty(Titles(TodoList.TodayId));
        Assert.Equal(["Visa", "Repair the car"], Titles(TodoList.BacklogId));
        Assert.Equal(holiday.Id, _sut.GetTask(visa.Id)!.ListId); // still in its own list
        Assert.Null(_sut.GetTask(visa.Id)!.DueDate); // the date that brought it to Today

        await _sut.SendToTodayAsync(car.Id);
        Assert.Equal(TodoList.TodayId, _sut.GetTask(car.Id)!.ListId);

        await _sut.RestorePlaceAsync(visa.Id, holiday.Id, null, Monday);
        Assert.Equal(["Visa", "Repair the car"], Titles(TodoList.TodayId));
    }

    [Fact]
    public async Task At_midnight_unchecked_items_stay_in_today_by_default()
    {
        await _sut.AddTaskAsync("Call the bank", TodoList.TodayId);
        var done = await _sut.AddTaskAsync("Groceries", TodoList.TodayId);
        await _sut.SetTaskDoneAsync(done.Id, true);

        _time.Advance(TimeSpan.FromDays(1));

        Assert.Equal(["Call the bank"], Titles(TodoList.TodayId));
    }

    [Fact]
    public async Task At_midnight_unchecked_items_can_go_to_the_backlog()
    {
        await _sut.SetTodayAtMidnightAsync(TodayAtMidnight.ToBacklog);
        var holiday = await _sut.CreateListAsync("Holiday");
        var passport = await _sut.AddTaskAsync("Passport", holiday.Id);
        var sunscreen = await _sut.AddTaskAsync("Sunscreen", holiday.Id);
        await _sut.SetTasksViewAsync([passport.Id, sunscreen.Id], TodoList.TodayId);
        await _sut.SetTaskDoneAsync(sunscreen.Id, true);
        await _sut.AddTaskAsync("Call the bank", TodoList.TodayId);
        Titles(TodoList.TodayId).ToList(); // the change of day is noted on the first day

        _time.Advance(TimeSpan.FromDays(1));

        Assert.Empty(Titles(TodoList.TodayId));
        Assert.Equal(["Call the bank", "Passport"], Titles(TodoList.BacklogId));
        Assert.Equal(holiday.Id, _sut.GetTask(passport.Id)!.ListId);
        Assert.Null(_sut.GetTask(sunscreen.Id)!.ViewIn); // checked: its view goes

        await _sut.SetTaskDoneAsync(sunscreen.Id, false);
        Assert.DoesNotContain("Sunscreen", Titles(TodoList.TodayId));
    }

    [Fact]
    public async Task The_change_of_day_is_saved_and_runs_once()
    {
        await _sut.SetTodayAtMidnightAsync(TodayAtMidnight.ToBacklog);
        await _sut.AddTaskAsync("Call the bank", TodoList.TodayId);
        _time.Advance(TimeSpan.FromDays(1));
        Titles(TodoList.TodayId).ToList();
        await _sut.AddTaskAsync("Groceries", TodoList.TodayId); // saves the change

        var reloaded = await ReloadAsync();

        Assert.Equal(["Groceries"], reloaded.TodoItems(TodoList.TodayId).Select(t => t.Title));
        Assert.Equal(_sut.Today, reloaded.TodoSettings.LastDay);
    }

    [Fact]
    public async Task A_locked_list_can_only_be_checked()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        var passport = await _sut.AddTaskAsync("Passport", holiday.Id);
        await _sut.SetListLockedAsync(holiday.Id, true);

        await _sut.SetTaskDoneAsync(passport.Id, true);
        await _sut.SetTasksDoneAsync([passport.Id], false);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.AddTaskAsync("Hat", holiday.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.RenameTaskAsync(passport.Id, "ID"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.DeleteTaskAsync(passport.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SetTaskDueDateAsync(passport.Id, Monday));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.AddSubtaskAsync(passport.Id, "Photo"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.RenameListAsync(holiday.Id, "Summer"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.DeleteListAsync(holiday.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SetListColorsAsync(holiday.Id, "#ff0000", null));

        await _sut.SetListLockedAsync(holiday.Id, false);
        await _sut.RenameTaskAsync(passport.Id, "ID");
    }

    [Fact]
    public async Task Today_and_backlog_can_have_colors()
    {
        await _sut.SetListColorsAsync(TodoList.TodayId, "#fde68a", "#1f2937");

        var today = (await ReloadAsync()).GetList(TodoList.TodayId)!;
        Assert.Equal(("Today", "#fde68a", "#1f2937"), (today.Name, today.Color, today.TextColor));
        Assert.Equal(["Today", "Backlog"], _sut.TodoLists.Select(l => l.Name));
    }

    [Fact]
    public async Task Duplicating_copies_the_items_without_their_views()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        await _sut.SetListColorsAsync(holiday.Id, "#bfdbfe", null);
        var passport = await _sut.AddTaskAsync("Passport", holiday.Id);
        await _sut.AddSubtaskAsync(passport.Id, "Photo");
        await _sut.SetTasksViewAsync([passport.Id], TodoList.TodayId);
        await _sut.CreateListAsync("Groceries");

        var copy = await _sut.DuplicateListAsync(holiday.Id);

        Assert.Equal(["Today", "Backlog", "Holiday", "Holiday (copy)", "Groceries"], _sut.TodoLists.Select(l => l.Name));
        Assert.Equal("#bfdbfe", copy.Color);
        var item = Assert.Single(_sut.TodoItems(copy.Id));
        Assert.NotEqual(passport.Id, item.Id);
        Assert.Equal("Photo", Assert.Single(item.Subtasks).Title);
        Assert.Null(item.ViewIn);
        Assert.Equal(["Passport"], Titles(TodoList.TodayId));
    }

    [Fact]
    public async Task Deleting_a_list_deletes_its_items_and_undo_puts_everything_back()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        await _sut.CreateListAsync("Groceries");
        var passport = await _sut.AddTaskAsync("Passport", holiday.Id);
        await _sut.AddTaskAsync("Car");
        await _sut.SetTasksViewAsync([passport.Id], TodoList.TodayId);

        var deleted = await _sut.DeleteListAsync(holiday.Id);

        Assert.Null(_sut.GetList(holiday.Id));
        Assert.Empty(Titles(TodoList.TodayId));
        Assert.Equal(["Car"], _sut.Tasks.Select(t => t.Title));

        await _sut.RestoreListAsync(deleted);

        Assert.Equal(["Today", "Backlog", "Holiday", "Groceries"], _sut.TodoLists.Select(l => l.Name));
        Assert.Equal(["Passport", "Car"], _sut.Tasks.Select(t => t.Title));
        Assert.Equal(["Passport"], Titles(TodoList.TodayId));
    }

    [Fact]
    public async Task Checking_all_returns_the_changed_items_to_undo()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        var a = await _sut.AddTaskAsync("Passport", holiday.Id);
        var b = await _sut.AddTaskAsync("Sunscreen", holiday.Id);
        await _sut.SetTaskDoneAsync(a.Id, true);

        var changed = await _sut.SetTasksDoneAsync([a.Id, b.Id], true);

        Assert.Equal([b.Id], changed);
        await _sut.SetTasksDoneAsync(changed, false);
        Assert.Equal([false, true], _sut.TodoItems(holiday.Id).Select(t => t.IsDone));
    }

    [Fact]
    public async Task Unchecking_an_item_whose_steps_are_all_done_unticks_the_steps_too()
    {
        var groceries = await _sut.AddTaskAsync("Groceries");
        var milk = await _sut.AddSubtaskAsync(groceries.Id, "Milk");
        await _sut.SetSubtaskDoneAsync(groceries.Id, milk.Id, true);

        await _sut.SetTasksDoneAsync([groceries.Id], false);

        Assert.False(_sut.GetTask(groceries.Id)!.Subtasks.Single().Done);
    }

    [Fact]
    public async Task Several_items_get_an_activity_and_a_date_at_once()
    {
        var music = Check("Music");
        await _sut.SaveActivityAsync(music);
        var list = await _sut.CreateListAsync("Concert");
        var a = await _sut.AddTaskAsync("Strings", list.Id);
        var b = await _sut.AddTaskAsync("Partition", list.Id);

        await _sut.LinkTasksAsync([a.Id, b.Id], music.Id);
        await _sut.SetTasksDueDateAsync([a.Id, b.Id], Monday.AddDays(1));

        Assert.All(_sut.TodoItems(list.Id), t => Assert.Equal((music.Id, Monday.AddDays(1)), (t.ActivityId!.Value, t.DueDate!.Value)));
    }

    [Fact]
    public void Tasks_saved_before_the_lists_go_to_the_backlog_without_their_planned_day()
    {
        var old = new TrackerData
        {
            Tasks =
            [
                new TaskItem { Title = "Planned today", PlannedDay = Monday },
                new TaskItem { Title = "Due", DueDate = Monday.AddDays(3) },
            ],
        };
        var json = TrackerJson.Serialize(old).Replace("\"listId\":\"00000000-0000-0000-0000-00000000d002\",", "");

        var tasks = TrackerJson.Deserialize(json).Tasks;

        Assert.DoesNotContain("listId", json);
        Assert.All(tasks, t => Assert.Equal(TodoList.BacklogId, t.ListId));
        Assert.All(tasks, t => Assert.Null(t.PlannedDay));
        Assert.Equal(Monday.AddDays(3), tasks[1].DueDate);
    }

    [Fact]
    public void Csv_has_a_line_per_item_with_quoting_and_no_formulas()
    {
        var items = new[]
        {
            new TaskItem { Title = "Passport, ID", DueDate = Monday, DoneAt = Monday.ToDateTime(TimeOnly.MinValue) },
            new TaskItem { Title = "=SUM(A1)", Subtasks = [new Subtask { Title = "Photo", Done = true }, new Subtask { Title = "Form" }] },
            new TaskItem { Title = "Say \"hi\"" },
        };

        var lines = TodoLists.Csv(items, _ => null).Split("\r\n");

        Assert.Equal("Done,Item,Date,Activity,Subtasks", lines[0]);
        Assert.Equal("yes,\"Passport, ID\",2026-11-16,,", lines[1]);
        Assert.Equal("no,'=SUM(A1),,,[x] Photo | [ ] Form", lines[2]);
        Assert.Equal("no,\"Say \"\"hi\"\"\",,,", lines[3]);
    }

    [Theory]
    [InlineData("Holiday list", "Holiday-list.csv")]
    [InlineData("a/b:c", "a-b-c.csv")]
    [InlineData("???", "list.csv")]
    public void Csv_file_name_comes_from_the_list_name(string name, string expected) =>
        Assert.Equal(expected, TodoLists.CsvFileName(name));

    [Fact]
    public async Task Lists_are_pinned_on_today_but_today_itself_cannot_be()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        await _sut.CreateListAsync("Groceries");

        await _sut.SetListPinnedAsync(holiday.Id, true);
        await _sut.SetListPinnedAsync(TodoList.BacklogId, true);

        Assert.Equal(["Backlog", "Holiday"], (await ReloadAsync()).PinnedLists.Select(l => l.Name));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SetListPinnedAsync(TodoList.TodayId, true));
    }

    [Fact]
    public async Task Today_shows_the_planned_activities_then_the_pinned_ones()
    {
        var stretch = Check("Stretch", Frequency.Daily);
        var guitar = Check("Guitar");
        guitar.PinnedOnToday = true;
        var both = Check("Run", Frequency.Daily);
        both.PinnedOnToday = true;
        var archived = Check("Old");
        archived.PinnedOnToday = true;
        archived.Archived = true;
        foreach (var a in new[] { stretch, guitar, both, archived, Check("Unplanned") })
        {
            await _sut.SaveActivityAsync(a);
        }

        Assert.Equal(["Stretch", "Run", "Guitar"], _sut.TodayActivities().Select(a => a.Name));
    }
}
