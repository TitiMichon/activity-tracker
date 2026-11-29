using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

public class XpTests
{
    private static readonly XpRules Rules = XpRules.Default;

    private static XpSummary Compute(IEnumerable<Activity>? activities = null, IEnumerable<Entry>? entries = null, IEnumerable<TaskItem>? tasks = null, DateOnly? today = null) =>
        XpCalculator.Compute(activities ?? [], entries ?? [], tasks ?? [], today ?? Monday, DayOfWeek.Monday);

    private static TaskItem DoneTask(DateOnly day, int hour = 10) => new() { Title = "Task", DoneAt = day.ToDateTime(new TimeOnly(hour, 0)) };

    private static XpDay Day(XpSummary xp, DateOnly date) => xp.Days.Single(d => d.Date == date);

    [Fact]
    public void Nothing_done_is_level_1_with_no_xp()
    {
        var xp = Compute();

        Assert.Equal(0, xp.Total);
        Assert.Equal(1, xp.Level.Level);
        Assert.Equal(100, xp.Level.Remaining);
        Assert.Empty(xp.Days);
    }

    [Fact]
    public void A_task_earns_xp_on_the_day_it_was_ticked_and_open_ones_nothing()
    {
        var xp = Compute(tasks: [DoneTask(Monday.AddDays(-2)), new TaskItem { Title = "Open" }]);

        Assert.Equal(Rules.Task, xp.Total);
        Assert.Equal(Monday.AddDays(-2), Assert.Single(xp.Days).Date);
        Assert.Equal(Rules.Task, xp.Sources.Tasks);
    }

    [Fact]
    public void Subtasks_count_fractionally_on_the_day_each_was_ticked()
    {
        var task = new TaskItem
        {
            Title = "Cleanup",
            Subtasks =
            [
                new Subtask { Title = "Windows", Done = true, DoneAt = Monday.AddDays(-1).ToDateTime(new TimeOnly(8, 0)) },
                new Subtask { Title = "Floor", Done = true, DoneAt = Monday.ToDateTime(new TimeOnly(8, 0)) },
                new Subtask { Title = "Bathroom" },
                new Subtask { Title = "Kitchen" },
            ],
        };

        var xp = Compute(tasks: [task]);

        Assert.Equal(Rules.Subtasks / 2, xp.Sources.Subtasks);
        Assert.Equal(Rules.Subtasks / 4, Day(xp, Monday).Sources.Subtasks);
        Assert.Equal(Rules.Subtasks / 4, Day(xp, Monday.AddDays(-1)).Sources.Subtasks);
    }

    [Fact]
    public void A_task_with_all_its_steps_is_worth_the_task_and_the_steps()
    {
        var task = DoneTask(Monday);
        task.Subtasks = [new Subtask { Title = "A", Done = true }, new Subtask { Title = "B", Done = true }];

        var xp = Compute(tasks: [task]);

        // The steps ticked before subtasks kept their time count on the day the task was ticked.
        Assert.Equal(Rules.Task + Rules.Subtasks, xp.Today);
    }

    [Fact]
    public void Each_entry_earns_xp_up_to_its_times_per_day_then_less()
    {
        var water = Check("Water");
        water.Schedule.TimesPerDay = 3;
        var entries = Enumerable.Range(0, 5).Select(i => On(water, Monday.AddDays(-10), hour: 8 + i)).ToList();

        var xp = Compute([water], entries);

        Assert.Equal(3 * Rules.Entry + 2 * Rules.ExtraEntry, xp.Sources.Entries);
    }

    [Fact]
    public void Entries_after_today_do_not_count()
    {
        var sport = Check();

        var xp = Compute([sport], [On(sport, Monday.AddDays(1))]);

        Assert.Equal(0, xp.Total);
    }

    [Fact]
    public void Entries_of_a_deleted_activity_do_not_count()
    {
        var sport = Check();

        var xp = Compute([], [On(sport, Monday)]);

        Assert.Equal(0, xp.Total);
    }

    [Fact]
    public void A_streak_adds_more_each_day_up_to_its_maximum()
    {
        var sport = Check("Sport", Frequency.Daily, start: Monday.AddDays(-9));
        var entries = Enumerable.Range(0, 10).Select(i => On(sport, Monday.AddDays(-i))).ToList();

        var xp = Compute([sport], entries);

        Assert.Equal(0, Day(xp, Monday.AddDays(-9)).Sources.Streaks);
        Assert.Equal(Rules.StreakStep, Day(xp, Monday.AddDays(-8)).Sources.Streaks);
        Assert.Equal(Rules.StreakMax, Day(xp, Monday).Sources.Streaks);
    }

    [Fact]
    public void A_missed_planned_day_starts_the_streak_again_and_unplanned_days_do_not()
    {
        // Monday, Wednesday, Friday: the weekend doesn't break the streak, a missed Wednesday does.
        var sport = Check("Sport", Frequency.Weekly, start: Monday.AddDays(-14));
        sport.Schedule.DaysOfWeek = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday];
        var entries = new[] { -14, -12, -10, -7, -3, 0 }.Select(d => On(sport, Monday.AddDays(d))).ToList();

        var xp = Compute([sport], entries);

        Assert.Equal(3 * Rules.StreakStep, Day(xp, Monday.AddDays(-7)).Sources.Streaks); // 4th in a row
        Assert.Equal(0, Day(xp, Monday.AddDays(-3)).Sources.Streaks); // Wednesday -5 was missed
        Assert.Equal(Rules.StreakStep, Day(xp, Monday).Sources.Streaks);
    }

    [Fact]
    public void An_archived_activity_keeps_the_xp_of_its_streak()
    {
        var sport = Check("Sport", Frequency.Daily, start: Monday.AddDays(-3));
        var entries = Enumerable.Range(1, 3).Select(i => On(sport, Monday.AddDays(-i))).ToList();
        var before = Compute([sport], entries).Total;

        sport.Archived = true;

        Assert.Equal(before, Compute([sport], entries).Total);
    }

    [Fact]
    public void Reaching_an_at_least_goal_earns_a_bonus_once_per_period()
    {
        var sport = Check();
        sport.Goal = new Goal { Period = GoalPeriod.Week, Target = 2 };
        // Last week: 3 times (one bonus, on the second). This week: once (no bonus yet).
        var entries = new[] { -7, -5, -4, 0 }.Select(d => On(sport, Monday.AddDays(d))).ToList();

        var xp = Compute([sport], entries);

        Assert.Equal(Rules.GoalWeek, xp.Sources.Goals);
        Assert.Equal(Rules.GoalWeek, Day(xp, Monday.AddDays(-5)).Sources.Goals);
    }

    [Fact]
    public void A_sum_goal_counts_the_values()
    {
        var guitar = Quantity();
        guitar.Goal = new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Sum, Target = 30 };

        var xp = Compute([guitar], [On(guitar, Monday, 20, hour: 8), On(guitar, Monday, 15, hour: 9), On(guitar, Monday.AddDays(-1), 10)]);

        Assert.Equal(Rules.GoalDay, xp.Sources.Goals);
    }

    [Fact]
    public void Staying_under_a_limit_earns_xp_for_each_finished_day_and_logging_never_costs()
    {
        var cigarettes = Check("Cigarettes", start: Monday.AddDays(-3));
        cigarettes.Goal = new Goal { Period = GoalPeriod.Day, Target = 5, Direction = GoalDirection.AtMost };
        var without = Compute([cigarettes]);

        // Within the limit on Friday, Saturday and Sunday (with cigarettes logged on Saturday), today not over yet.
        var logged = Enumerable.Range(0, 4).Select(i => On(cigarettes, Monday.AddDays(-2), hour: 8 + i)).ToList();
        var with = Compute([cigarettes], logged);

        Assert.Equal(3 * Rules.LimitDay, without.Sources.Limits);
        Assert.Equal(0, without.Sources.Entries);
        Assert.Equal(without.Total, with.Total);
        Assert.Equal(3 * Rules.GoalDay, with.Sources.Goals);
        Assert.Equal(0, with.Today);
    }

    [Fact]
    public void Going_over_a_limit_only_forgoes_that_day_and_restarts_its_streak()
    {
        var cigarettes = Check("Cigarettes", start: Monday.AddDays(-4));
        cigarettes.Goal = new Goal { Period = GoalPeriod.Day, Target = 1, Direction = GoalDirection.AtMost };
        var entries = new[] { On(cigarettes, Monday.AddDays(-2), hour: 8), On(cigarettes, Monday.AddDays(-2), hour: 9) };

        var xp = Compute([cigarettes], entries);

        Assert.DoesNotContain(xp.Days, d => d.Date == Monday.AddDays(-2));
        Assert.Equal(Rules.StreakStep, Day(xp, Monday.AddDays(-3)).Sources.Streaks);
        Assert.Equal(0, Day(xp, Monday.AddDays(-1)).Sources.Streaks);
        Assert.True(xp.Total > 0);
    }

    [Fact]
    public void A_weekly_limit_earns_its_bonus_when_the_week_ends_within_it()
    {
        var coffee = Check("Coffee", start: Monday.AddDays(-14));
        coffee.Goal = new Goal { Period = GoalPeriod.Week, Target = 3, Direction = GoalDirection.AtMost };
        // Two weeks ago: 4 coffees (over); last week: 2 (within).
        var entries = new[] { -14, -13, -12, -11, -7, -6 }.Select(d => On(coffee, Monday.AddDays(d))).ToList();

        var xp = Compute([coffee], entries);

        Assert.Equal(Rules.GoalWeek, xp.Sources.Goals);
        Assert.Equal(Rules.GoalWeek, Day(xp, Monday.AddDays(-1)).Sources.Goals);
    }

    [Fact]
    public void An_archived_limit_stops_counting_after_its_last_entry()
    {
        var cigarettes = Check("Cigarettes", start: Monday.AddDays(-10));
        cigarettes.Goal = new Goal { Period = GoalPeriod.Day, Target = 5, Direction = GoalDirection.AtMost };
        cigarettes.Archived = true;

        var xp = Compute([cigarettes], [On(cigarettes, Monday.AddDays(-8))]);

        Assert.Equal(Monday.AddDays(-8), xp.Days.Max(d => d.Date));
    }

    [Fact]
    public void A_day_counts_at_most_the_daily_cap()
    {
        var tasks = Enumerable.Range(0, 30).Select(_ => DoneTask(Monday)).ToList();

        var xp = Compute(tasks: tasks);

        Assert.Equal((int)Rules.DailyCap, xp.Today);
        Assert.Equal((int)Rules.DailyCap, xp.Total);
        Assert.Equal(30 * Rules.Task - Rules.DailyCap, xp.OverCap);
        Assert.Equal(30 * Rules.Task, xp.Sources.Raw);
    }

    [Theory]
    [InlineData(0, 1, 0, 100)]
    [InlineData(99, 1, 0, 100)]
    [InlineData(100, 2, 100, 250)]
    [InlineData(250, 3, 250, 450)]
    [InlineData(449, 3, 250, 450)]
    public void Each_level_needs_more_xp_than_the_one_before(int xp, int level, int start, int next)
    {
        var l = XpLevel.For(xp);

        Assert.Equal((level, start, next), (l.Level, l.Start, l.Next));
    }

    [Fact]
    public void Rules_can_be_tuned()
    {
        var rules = XpRules.Default with { Task = 3, DailyCap = 1000 };

        var xp = XpCalculator.Compute([], [], [DoneTask(Monday)], Monday, DayOfWeek.Monday, rules);

        Assert.Equal(3, xp.Total);
    }

    [Fact]
    public void A_few_years_of_data_are_computed_quickly()
    {
        var activities = Enumerable.Range(0, 20).Select(i =>
        {
            var a = Check($"A{i}", i % 2 == 0 ? Frequency.Daily : Frequency.None, start: Monday.AddDays(-3 * 365));
            if (i % 5 == 0)
            {
                a.Goal = new Goal { Period = GoalPeriod.Day, Target = 3, Direction = GoalDirection.AtMost };
            }
            else if (i % 3 == 0)
            {
                a.Goal = new Goal { Period = GoalPeriod.Week, Target = 4 };
            }

            return a;
        }).ToList();
        var entries = Enumerable.Range(0, 3 * 365).SelectMany(d => activities.Select(a => On(a, Monday.AddDays(-d)))).ToList();
        var tasks = Enumerable.Range(0, 3000).Select(i => DoneTask(Monday.AddDays(-(i % 1000)))).ToList();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var xp = Compute(activities, entries, tasks);
        watch.Stop();

        Assert.True(xp.Total > 0);
        Assert.True(watch.ElapsedMilliseconds < 2000, $"{watch.ElapsedMilliseconds} ms");
    }
}

/// <summary>XP follows the data through the service: undo, delete and import give it back as it was.</summary>
public class XpServiceTests
{
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public XpServiceTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
        _sut.EnsureLoadedAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Ticking_then_unticking_a_task_gives_the_xp_back()
    {
        var task = await _sut.AddTaskAsync("Call mum");

        await _sut.SetTaskDoneAsync(task.Id, true);
        Assert.Equal(XpRules.Default.Task, _sut.Xp().Today);

        await _sut.SetTaskDoneAsync(task.Id, false);
        Assert.Equal(0, _sut.Xp().Total);
    }

    [Fact]
    public async Task Deleting_an_entry_and_undoing_it_restores_the_same_xp()
    {
        var sport = TestData.Check();
        await _sut.SaveActivityAsync(sport);
        var entry = await _sut.LogAsync(sport.Id);
        var with = _sut.Xp().Total;

        await _sut.DeleteEntryAsync(entry.Id);
        Assert.Equal(0, _sut.Xp().Total);

        await _sut.SaveEntryAsync(entry);
        Assert.Equal(with, _sut.Xp().Total);
    }

    [Fact]
    public async Task Subtasks_keep_the_time_they_were_ticked_and_untick_all_takes_their_xp_back()
    {
        var task = await _sut.AddTaskAsync("Groceries");
        var milk = await _sut.AddSubtaskAsync(task.Id, "Milk");
        await _sut.AddSubtaskAsync(task.Id, "Bread");

        await _sut.SetSubtaskDoneAsync(task.Id, milk.Id, true);
        Assert.Equal(_sut.Now, milk.DoneAt);
        Assert.Equal(XpRules.Default.Subtasks / 2, _sut.Xp().Sources.Subtasks);

        await _sut.UntickAllSubtasksAsync(task.Id);
        Assert.Null(milk.DoneAt);
        Assert.Equal(0, _sut.Xp().Total);
    }

    [Fact]
    public async Task An_import_brings_the_xp_of_its_history()
    {
        var task = await _sut.AddTaskAsync("Call mum");
        await _sut.SetTaskDoneAsync(task.Id, true);
        var json = _sut.Export();
        var xp = _sut.Xp().Total;

        await _sut.ClearAsync();
        Assert.Equal(0, _sut.Xp().Total);

        await _sut.ImportAsync(json);
        Assert.Equal(xp, _sut.Xp().Total);
    }

    [Fact]
    public async Task Today_is_recomputed_when_the_day_turns()
    {
        var task = await _sut.AddTaskAsync("Call mum");
        await _sut.SetTaskDoneAsync(task.Id, true);
        Assert.Equal(XpRules.Default.Task, _sut.Xp().Today);

        _time.Advance(TimeSpan.FromDays(1));

        Assert.Equal(0, _sut.Xp().Today);
        Assert.Equal(XpRules.Default.Task, _sut.Xp().Total);
    }
}
