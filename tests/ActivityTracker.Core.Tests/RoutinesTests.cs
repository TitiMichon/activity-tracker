using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Routines (#291): elements with cares whose to-dos come into Today once due.</summary>
public class RoutinesTests
{
    private static readonly DateOnly Day = new(2026, 12, 10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

    private void Go(int days) => _time.Advance(TimeSpan.FromDays(days));

    private async Task<(TrackerService Sut, TodoList Plants, RoutineItem Begonia, RoutineCare Water)> Watered(int every = 14, DateOnly? start = null)
    {
        var sut = new TrackerService(EmptyStore(), _time);
        await sut.EnsureLoadedAsync();
        var plants = await sut.CreateRoutineAsync("Plants", "🪴");
        var begonia = await sut.AddRoutineItemAsync(plants.Id, "Begonia");
        var water = new RoutineCare { Name = "Water", Every = every, StartDate = start ?? Day };
        await sut.SaveCareAsync(plants.Id, begonia.Id, water);
        return (sut, plants, begonia, water);
    }

    private static IReadOnlyList<TaskItem> Today(TrackerService sut) => sut.TodoItems(TodoList.TodayId);

    [Fact]
    public void Every_n_counts_from_the_last_time_done()
    {
        var care = new RoutineCare { Every = 14, StartDate = Day };

        Assert.Equal(Day, Routines.NextDue(care, null));
        Assert.Equal(Day.AddDays(17), Routines.NextDue(care, Day.AddDays(3)));
        care.Repeat = CareRepeat.EveryWeeks;
        care.Every = 2;
        Assert.Equal(Day.AddDays(14), Routines.NextDue(care, Day));
        care.Repeat = CareRepeat.EveryMonths;
        care.Every = 6;
        Assert.Equal(new DateOnly(2027, 6, 10), Routines.NextDue(care, Day));
    }

    [Fact]
    public void Days_of_the_month_take_the_next_one_and_the_last_day_of_short_months()
    {
        var care = new RoutineCare { Repeat = CareRepeat.DaysOfMonth, Days = [1, 15], StartDate = Day };

        Assert.Equal(new DateOnly(2026, 12, 15), Routines.NextDue(care, null));
        Assert.Equal(new DateOnly(2027, 1, 1), Routines.NextDue(care, new DateOnly(2026, 12, 15)));
        care.Days = [31];
        Assert.Equal(new DateOnly(2027, 2, 28), Routines.NextDue(care, new DateOnly(2027, 1, 31)));
        Assert.Equal("on the 1st, 2nd and 31st", Routines.Describe(new RoutineCare { Repeat = CareRepeat.DaysOfMonth, Days = [31, 1, 2] }));
    }

    [Fact]
    public async Task A_care_due_shows_in_today_and_stays_until_checked()
    {
        var (sut, plants, _, water) = await Watered();

        var todo = Assert.Single(Today(sut));
        Assert.Equal("Water · Begonia", todo.Title);
        Assert.Equal(plants.Id, todo.ListId);
        Assert.Equal(water.Id, todo.CareId);

        Go(3); // not done: still there, late
        todo = Assert.Single(Today(sut));
        Assert.Equal(Day, todo.DueDate);

        await sut.SetTaskDoneAsync(todo.Id, true);
        Assert.Equal((Day.AddDays(3), Day.AddDays(17)), sut.CareDates(water)); // 14 days after it was done
        Go(1);
        Assert.Empty(Today(sut));
        Go(13);
        Assert.Single(Today(sut));
    }

    [Fact]
    public async Task A_care_not_due_yet_waits_and_can_be_done_early()
    {
        var (sut, _, _, water) = await Watered(start: Day.AddDays(5));
        Assert.Empty(Today(sut));

        Go(2);
        await sut.CareDoneAsync(water.Id); // watered early
        Assert.Equal((Day.AddDays(2), Day.AddDays(16)), sut.CareDates(water));
        Go(3);
        Assert.Empty(Today(sut)); // its start no longer counts
    }

    [Fact]
    public async Task Renaming_and_deleting_follow_on_the_open_todo()
    {
        var (sut, plants, begonia, water) = await Watered();

        await sut.SaveRoutineItemAsync(plants.Id, begonia.Id, "Big begonia", "🌺");
        Assert.Equal("Water · Big begonia", Assert.Single(Today(sut)).Title);

        await sut.DeleteCareAsync(plants.Id, begonia.Id, water.Id);
        Assert.Empty(Today(sut));
    }

    [Fact]
    public async Task A_new_rhythm_moves_the_open_todo()
    {
        var (sut, plants, begonia, water) = await Watered();
        await sut.SetTaskDoneAsync(Assert.Single(Today(sut)).Id, true);
        Go(7);

        await sut.SaveCareAsync(plants.Id, begonia.Id, new RoutineCare { Id = water.Id, Name = "Water", Every = 5, StartDate = Day });

        Assert.Single(Today(sut)); // 5 days after it was done: due since 2 days
    }

    [Fact]
    public async Task A_duplicated_element_or_routine_gets_its_own_cares()
    {
        var (sut, plants, begonia, water) = await Watered();

        var copy = await sut.DuplicateRoutineItemAsync(plants.Id, begonia.Id);
        Assert.Equal("Begonia 2", copy.Name);
        Assert.NotEqual(water.Id, Assert.Single(copy.Cares).Id);
        Assert.Equal(2, Today(sut).Count);

        var routine = await sut.DuplicateListAsync(plants.Id);
        Assert.True(routine.IsRoutine);
        Assert.Equal(2, routine.Routine!.Count);
        Assert.DoesNotContain(routine.Routine.SelectMany(i => i.Cares), c => c.Id == water.Id);
    }

    [Fact]
    public async Task The_calendar_shows_a_routine_s_tasks_done_due_and_planned_once_asked()
    {
        var (sut, plants, _, water) = await Watered(every: 7);
        Assert.Empty(sut.RoutinesOn(Day)); // not asked

        await sut.SetShowInCalendarAsync(plants.Id, true);
        Assert.Equal(RoutineDayState.Due, Assert.Single(sut.RoutinesOn(Day)).State);
        Assert.Equal(RoutineDayState.Planned, Assert.Single(sut.RoutinesOn(Day.AddDays(7))).State); // as if done today
        Assert.Empty(sut.RoutinesOn(Day.AddDays(3)));

        Go(2);
        await sut.CareDoneAsync(water.Id); // done 2 days late
        Assert.Equal(RoutineDayState.Done, Assert.Single(sut.RoutinesOn(Day.AddDays(2))).State);
        Assert.Empty(sut.RoutinesOn(Day.AddDays(7)));
        Assert.Single(sut.RoutinesOn(Day.AddDays(9)));
        Assert.Single(sut.RoutinesOn(Day.AddDays(16)));
    }

    [Fact]
    public async Task A_routine_survives_saving_and_loading()
    {
        var store = EmptyStore();
        var sut = new TrackerService(store, _time);
        await sut.EnsureLoadedAsync();
        var plants = await sut.CreateRoutineAsync("Plants", "🪴");
        var begonia = await sut.AddRoutineItemAsync(plants.Id, "Begonia", "🌺");
        await sut.SaveCareAsync(plants.Id, begonia.Id, new RoutineCare { Name = "Fertilize", Repeat = CareRepeat.DaysOfMonth, Days = [1], StartDate = Day });

        var again = new TrackerService(store, _time);
        await again.EnsureLoadedAsync();

        var list = again.GetList(plants.Id)!;
        Assert.Equal("🪴", list.Icon);
        var care = Assert.Single(Assert.Single(list.Routine!).Cares);
        Assert.Equal([1], care.Days);
        Assert.Equal(CareRepeat.DaysOfMonth, care.Repeat);
    }
}
