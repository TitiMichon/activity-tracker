using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>How a tracker block looks in the Track tab (#98): its color of the day and its "goal met" check.</summary>
public class TrackerDisplayTests
{
    [Fact]
    public void A_scale_takes_the_color_of_the_level_unless_it_keeps_its_own()
    {
        var mood = Mood();
        mood.Color = "#123456";
        var great = new TrackerValue(mood.Options[2], 0);

        Assert.Equal("#00ff00", TrackerDisplay.Color(mood, great));
        Assert.Equal("#123456", TrackerDisplay.Color(mood, new TrackerValue(null, 0))); // nothing picked yet

        mood.UseScaleColors = false;
        Assert.Equal("#123456", TrackerDisplay.Color(mood, great));
    }

    [Fact]
    public void Other_trackers_keep_their_color()
    {
        var water = Quantity("Water", "glasses");
        water.Color = "#0000ff";

        Assert.Equal("#0000ff", TrackerDisplay.Color(water, new TrackerValue(null, 3, Goal: 8)));
    }

    [Fact]
    public void The_daily_goal_or_the_objective_of_the_period_is_met()
    {
        var water = Quantity("Water", "glasses");
        Assert.False(TrackerDisplay.GoalMet(water, new TrackerValue(null, 7, Goal: 8), [], Monday, DayOfWeek.Monday));
        Assert.True(TrackerDisplay.GoalMet(water, new TrackerValue(null, 8, Goal: 8), [], Monday, DayOfWeek.Monday));

        var run = Check("Run");
        run.Goal = new Goal { Period = GoalPeriod.Week, Target = 2 };
        List<Entry> entries = [On(run, Monday.AddDays(-1)), On(run, Monday)]; // Sunday is last week
        var value = new TrackerValue(null, 1);
        Assert.False(TrackerDisplay.GoalMet(run, value, entries, Monday, DayOfWeek.Monday));
        entries.Add(On(run, Monday.AddDays(2)));
        Assert.True(TrackerDisplay.GoalMet(run, value, entries, Monday.AddDays(2), DayOfWeek.Monday));
    }

    [Fact]
    public void A_limit_is_never_met()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.Goal = new Goal { Period = GoalPeriod.Week, Target = 10, Direction = GoalDirection.AtMost };

        Assert.False(TrackerDisplay.GoalMet(coffee, new TrackerValue(null, 0, Limit: 3), [], Monday, DayOfWeek.Monday));
    }

    [Fact]
    public void Only_a_check_without_a_daily_target_is_a_toggle()
    {
        Assert.True(TrackerDisplay.IsToggle(Check(), new TrackerValue(null, 1)));
        Assert.False(TrackerDisplay.IsToggle(Check(), new TrackerValue(null, 1, Goal: 3)));
        Assert.False(TrackerDisplay.IsToggle(Quantity(), new TrackerValue(null, 1)));
        Assert.False(TrackerDisplay.IsToggle(Mood(), new TrackerValue(null, 0)));
    }
}
