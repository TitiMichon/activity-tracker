using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>"At most" goals (#36): staying within the limit is the success.</summary>
public class LimitGoalTests
{
    private static Activity Cigarettes(double limit = 5, GoalPeriod period = GoalPeriod.Day, DateOnly? start = null)
    {
        var a = Check("Cigarettes", start: start ?? Monday.AddDays(-10));
        a.Goal = new Goal { Period = period, Metric = GoalMetric.Count, Target = limit, Direction = GoalDirection.AtMost };
        return a;
    }

    private static IEnumerable<Entry> Times(Activity a, DateOnly date, int count) =>
        Enumerable.Range(0, count).Select(i => On(a, date, hour: 8 + i));

    [Fact]
    public void Existing_goals_are_at_least()
    {
        Assert.Equal(GoalDirection.AtLeast, new Goal().Direction);
        var data = TrackerJson.Deserialize("""
            {"schemaVersion":2,"activities":[{"name":"Sport","goal":{"period":"Week","metric":"Count","target":3}}]}
            """);
        Assert.Equal(GoalDirection.AtLeast, data.Activities.Single().Goal!.Direction);
    }

    [Fact]
    public void Direction_is_an_optional_field_written_only_for_limits()
    {
        var atLeast = Check();
        atLeast.Goal = new Goal();
        var limit = Cigarettes();

        var json = TrackerJson.Serialize(new TrackerData { Activities = [atLeast, limit] });

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(json, "\"direction\""));
        Assert.Contains("\"direction\":\"AtMost\"", json);
        Assert.Equal(TrackerData.CurrentSchemaVersion, TrackerJson.Deserialize(json).SchemaVersion);
        Assert.Equal(GoalDirection.AtMost, TrackerJson.Deserialize(json).Activities[1].Goal!.Direction);
    }

    [Fact]
    public void Within_the_limit_is_met_and_over_it_is_not()
    {
        var a = Cigarettes(5);

        var within = GoalCalculator.Progress(a, [.. Times(a, Monday, 3)], Monday, DayOfWeek.Monday)!;
        Assert.True(within.IsLimit);
        Assert.True(within.IsMet);
        Assert.False(within.IsOver);
        Assert.Equal(2, within.Remaining);
        Assert.Equal(0.6, within.Ratio, 5);

        var atLimit = GoalCalculator.Progress(a, [.. Times(a, Monday, 5)], Monday, DayOfWeek.Monday)!;
        Assert.True(atLimit.IsMet);

        var over = GoalCalculator.Progress(a, [.. Times(a, Monday, 7)], Monday, DayOfWeek.Monday)!;
        Assert.False(over.IsMet);
        Assert.True(over.IsOver);
        Assert.Equal(2, over.Excess);
        Assert.Equal(1, over.Ratio);
    }

    [Fact]
    public void Nothing_logged_meets_a_limit_even_of_zero()
    {
        var a = Cigarettes(0);
        Assert.True(GoalCalculator.Progress(a, [], Monday, DayOfWeek.Monday)!.IsMet);
        var one = GoalCalculator.Progress(a, [On(a, Monday)], Monday, DayOfWeek.Monday)!;
        Assert.True(one.IsOver);
        Assert.Equal(1, one.Ratio);
    }

    [Fact]
    public void Sum_limit_adds_values()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.Goal = new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Sum, Target = 2, Direction = GoalDirection.AtMost };

        var p = GoalCalculator.Progress(coffee, [On(coffee, Monday, 1), On(coffee, Monday, 1.5)], Monday, DayOfWeek.Monday)!;

        Assert.Equal(2.5, p.Current);
        Assert.True(p.IsOver);
        Assert.Equal("at most 2 cups per day", GoalCalculator.Describe(coffee));
    }

    [Fact]
    public void Describe_says_at_most()
    {
        Assert.Equal("at most 5× per day", GoalCalculator.Describe(Cigarettes(5)));
    }

    [Fact]
    public void Validation_allows_a_zero_limit_but_not_a_negative_one()
    {
        Assert.Empty(ActivityValidator.Validate(Cigarettes(0)));
        Assert.Contains("Objective limit cannot be negative.", ActivityValidator.Validate(Cigarettes(-1)));

        var atLeast = Check();
        atLeast.Goal = new Goal { Target = 0 };
        Assert.Contains("Objective target must be greater than 0.", ActivityValidator.Validate(atLeast));
    }

    [Fact]
    public void Limit_days_are_judged_from_the_start_date_to_the_deadline()
    {
        var a = Cigarettes(2, start: Monday.AddDays(-2));
        a.Deadline = Monday;
        Entry[] entries = [.. Times(a, Monday.AddDays(-1), 3), .. Times(a, Monday, 1)];

        var days = GoalCalculator.LimitDays(a, entries, Monday.AddDays(-5), Monday.AddDays(5), DayOfWeek.Monday);

        Assert.Equal([Monday.AddDays(-2), Monday.AddDays(-1), Monday], days.Select(d => d.Date));
        Assert.Equal([true, false, true], days.Select(d => d.Within));
        Assert.Equal([0.0, 3, 1], days.Select(d => d.SoFar));
    }

    [Fact]
    public void Weekly_limit_counts_the_week_so_far_including_days_before_the_range()
    {
        var a = Cigarettes(10, GoalPeriod.Week);
        // Mon 16 (week start) 6, Wed 18: 3 more (9, within), Thu 19: 2 more (11, over), next Mon 23: new week.
        Entry[] entries = [.. Times(a, Monday, 6), .. Times(a, Monday.AddDays(2), 3), .. Times(a, Monday.AddDays(3), 2), On(a, Monday.AddDays(7))];

        var days = GoalCalculator.LimitDays(a, entries, Monday.AddDays(1), Monday.AddDays(7), DayOfWeek.Monday);

        Assert.Equal(Monday.AddDays(1), days[0].Date);
        Assert.Equal(6, days[0].SoFar); // Monday's entries count although Monday is out of the range
        Assert.Equal(9, days[1].SoFar);
        Assert.True(days[1].Within);
        Assert.False(days[2].Within);
        Assert.False(days[5].Within); // Sunday: the week stays over
        Assert.Equal(1, days[6].SoFar);
        Assert.True(days[6].Within);
    }

    [Fact]
    public void No_limit_days_without_an_at_most_goal()
    {
        var a = Check();
        a.Goal = new Goal { Period = GoalPeriod.Day, Target = 1 };
        Assert.Empty(GoalCalculator.LimitDays(a, [], Monday.AddDays(-5), Monday, DayOfWeek.Monday));
        Assert.Empty(GoalCalculator.LimitDays(Check(), [], Monday.AddDays(-5), Monday, DayOfWeek.Monday));
    }

    [Fact]
    public void Streak_counts_days_within_the_limit_even_without_entries()
    {
        var a = Cigarettes(5, start: Monday.AddDays(-6));
        // Over on Mon 9 (day -7, before the start: ignored) and Wed 11 (day -5), within otherwise.
        Entry[] entries = [.. Times(a, Monday.AddDays(-7), 9), .. Times(a, Monday.AddDays(-5), 6), .. Times(a, Monday.AddDays(-1), 4)];

        // Days -4 .. -1 are within (4 days); today is not over yet and within: not counted.
        Assert.Equal(4, StreakCalculator.Current(a, entries, Monday));
        Assert.Equal(4, StreakCalculator.Longest(a, entries, Monday));
    }

    [Fact]
    public void Going_over_the_limit_today_breaks_the_streak()
    {
        var a = Cigarettes(5, start: Monday.AddDays(-3));
        var entries = Times(a, Monday, 6).ToList();

        Assert.Equal(0, StreakCalculator.Current(a, entries, Monday));
        Assert.Equal(3, StreakCalculator.Longest(a, entries, Monday));
    }

    [Fact]
    public void Limit_streak_ignores_the_schedule()
    {
        var a = Cigarettes(5, start: Monday.AddDays(-3));
        a.Schedule = new Schedule { Frequency = Frequency.Weekly, DaysOfWeek = [DayOfWeek.Saturday] };
        Assert.Equal(3, StreakCalculator.Current(a, [], Monday));
    }

    [Fact]
    public void Heatmap_shows_how_far_under_the_limit_and_flags_days_over_it()
    {
        var a = Cigarettes(4, start: Monday.AddDays(-1));
        Entry[] entries = [.. Times(a, Monday.AddDays(-2), 1), .. Times(a, Monday.AddDays(-1), 6), .. Times(a, Monday, 3)];

        var map = HeatmapBuilder.Build(a, entries, Monday.AddDays(-2), Monday.AddDays(1), DayOfWeek.Monday, today: Monday);
        var cells = map.Cells.ToList();

        Assert.True(map.IsLimit);
        Assert.Equal(0, cells[0].Level); // before the start date: not judged
        Assert.False(cells[0].OverLimit);
        Assert.True(cells[1].OverLimit);
        Assert.Equal(HeatmapBuilder.MaxLevel, cells[1].Level);
        Assert.False(cells[2].OverLimit);
        Assert.Equal(1, cells[2].Level); // 3 of 4: a quarter left
        Assert.Equal(0, cells[3].Level); // tomorrow: not judged yet
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    public void Limit_level_is_stronger_the_further_under(double soFar, int expected)
    {
        Assert.Equal(expected, HeatmapBuilder.LimitLevel(new LimitDay(Monday, soFar, soFar <= 4), 4));
    }

    [Fact]
    public void Heatmap_of_an_at_least_goal_is_unchanged()
    {
        var a = Check();
        a.Goal = new Goal { Period = GoalPeriod.Day, Target = 1 };
        var map = HeatmapBuilder.Build(a, [On(a, Monday)], Monday.AddDays(-1), Monday, DayOfWeek.Monday, Monday);
        Assert.False(map.IsLimit);
        Assert.Equal([0, 4], map.Cells.Select(c => c.Level));
        Assert.All(map.Cells, c => Assert.False(c.OverLimit));
    }

    [Fact]
    public void Tracker_value_knows_a_daily_limit_is_exceeded()
    {
        Assert.False(new TrackerValue(null, 5, Limit: 5).IsOver);
        Assert.True(new TrackerValue(null, 6, Limit: 5).IsOver);
        Assert.False(new TrackerValue(null, 6, 5).IsOver);
    }
}

public class LimitTrackerServiceTests
{
    [Fact]
    public async Task Tracker_value_carries_the_daily_limit()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        var sut = new TrackerService(new InMemoryTrackerStore(), time);
        await sut.EnsureLoadedAsync();
        var smoke = Quantity("Cigarettes", ""); // a check tracker is done or not: it never goes over
        smoke.IsTracker = true;
        smoke.Goal = new Goal { Period = GoalPeriod.Day, Target = 1, Direction = GoalDirection.AtMost };
        await sut.SaveActivityAsync(smoke);

        await sut.StepTrackerAsync(smoke.Id, +1);
        Assert.Equal(new TrackerValue(null, 1, Limit: 1), sut.TrackerValueOn(smoke, sut.Today));
        await sut.StepTrackerAsync(smoke.Id, +1);
        Assert.True(sut.TrackerValueOn(smoke, sut.Today).IsOver);
    }
}
