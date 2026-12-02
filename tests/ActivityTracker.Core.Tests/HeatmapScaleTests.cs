using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The heatmaps' color scales (#126): activities in steps of their set amount, trackers by their own kind.</summary>
public class HeatmapScaleTests
{
    private static Activity Minutes(double? defaultValue = null, Goal? goal = null, bool tracker = false)
    {
        var a = Quantity();
        a.Unit = "min";
        a.DefaultValue = defaultValue;
        a.Goal = goal;
        a.IsTracker = tracker;
        return a;
    }

    private static int Level(Activity a, double value) =>
        HeatmapBuilder.Build(a, value == 0 ? [] : [On(a, Monday, value)], Monday, Monday, DayOfWeek.Monday).Cells.Single().Level;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(15, 1)]
    [InlineData(30, 1)]
    [InlineData(59, 1)]
    [InlineData(60, 2)]
    [InlineData(90, 3)]
    [InlineData(120, 4)]
    [InlineData(300, 4)]
    public void A_quantity_activity_counts_in_steps_of_its_default_value(double minutes, int level)
    {
        Assert.Equal(level, Level(Minutes(defaultValue: 30), minutes));
    }

    [Fact]
    public void Without_a_default_value_the_step_is_the_daily_goal()
    {
        var a = Minutes(goal: new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Sum, Target = 20 });

        Assert.Equal(20, HeatmapScale.Step(a));
        Assert.Equal(2, Level(a, 45));
        Assert.Null(HeatmapScale.Step(Minutes(goal: new Goal { Period = GoalPeriod.Week, Metric = GoalMetric.Sum, Target = 150 })));
        Assert.Equal(30, HeatmapScale.Step(Minutes(defaultValue: 30, goal: new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Sum, Target = 20 })));
    }

    [Fact]
    public void Without_a_set_amount_a_quantity_is_relative_to_the_busiest_day()
    {
        var a = Minutes();
        var map = HeatmapBuilder.Build(a, [On(a, Monday, 10), On(a, Monday.AddDays(1), 40)], Monday, Monday.AddDays(1), DayOfWeek.Monday);

        Assert.Equal([1, 4], map.Cells.Select(c => c.Level));
        Assert.All(map.Cells, c => Assert.Null(c.Intensity));
    }

    [Fact]
    public void A_check_activity_is_done_or_not()
    {
        var a = Check("Water", Frequency.Daily);
        a.Schedule.TimesPerDay = 8;
        var map = HeatmapBuilder.Build(a, [On(a, Monday), On(a, Monday), On(a, Monday.AddDays(1))], Monday, Monday.AddDays(2), DayOfWeek.Monday);

        Assert.Equal([4, 4, 0], map.Cells.Select(c => c.Level));
    }

    [Fact]
    public void A_quantity_tracker_is_as_strong_as_its_amount_full_at_its_goal_or_limit()
    {
        var water = Minutes(tracker: true);
        water.DailyGoal = 8;
        var cells = HeatmapBuilder.Build(water, [On(water, Monday, 2), On(water, Monday.AddDays(1), 8), On(water, Monday.AddDays(2), 12)], Monday, Monday.AddDays(3), DayOfWeek.Monday).Cells.ToList();

        Assert.Equal([0.25, 1, 1], cells.Take(3).Select(c => c.Intensity));
        Assert.Equal([1, 4, 4, 0], cells.Select(c => c.Level));
        Assert.Null(cells[3].Intensity);

        var coffee = Minutes(tracker: true);
        coffee.DailyLimit = 4;
        Assert.Equal(0.5, HeatmapScale.Intensity(coffee, 2, 10));
        Assert.False(HeatmapBuilder.Build(coffee, [On(coffee, Monday, 6)], Monday, Monday, DayOfWeek.Monday).Cells.Single().OverLimit);
    }

    [Fact]
    public void Without_a_goal_or_limit_a_quantity_tracker_is_full_at_the_period_highest_value()
    {
        var steps = Minutes(tracker: true);
        var cells = HeatmapBuilder.Build(steps, [On(steps, Monday, 3), On(steps, Monday.AddDays(1), 12)], Monday, Monday.AddDays(1), DayOfWeek.Monday).Cells.ToList();

        Assert.Equal([0.25, 1], cells.Select(c => c.Intensity));
    }

    [Fact]
    public void Check_and_scale_trackers_have_two_states_and_the_level_color()
    {
        var pill = Check();
        pill.IsTracker = true;
        var pills = HeatmapBuilder.Build(pill, [On(pill, Monday)], Monday, Monday.AddDays(1), DayOfWeek.Monday).Cells.ToList();
        Assert.Equal([4, 0], pills.Select(c => c.Level));
        Assert.All(pills, c => Assert.Null(c.Intensity));

        var mood = Mood();
        mood.IsTracker = true;
        var day = HeatmapBuilder.Build(mood, [On(mood, Monday, optionId: "bad")], Monday, Monday, DayOfWeek.Monday).Cells.Single();
        Assert.Equal(4, day.Level);
        Assert.Equal(mood.FindOption("bad")!.Color, day.Color);
    }
}
