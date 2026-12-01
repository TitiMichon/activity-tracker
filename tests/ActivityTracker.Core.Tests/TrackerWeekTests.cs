using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The day squares of the Track tab's week view (#99).</summary>
public class TrackerWeekTests
{
    private static readonly DateOnly Wednesday = Monday.AddDays(2);

    private static TrackerDay Day(Activity t, TrackerValue value, DateOnly date, IEnumerable<Entry>? entries = null) =>
        TrackerWeek.Day(t, value, entries ?? [], date, Wednesday, DayOfWeek.Monday);

    [Fact]
    public void The_week_starts_on_the_chosen_day()
    {
        Assert.Equal(Monday, TrackerWeek.Days(Wednesday, DayOfWeek.Monday)[0]);
        Assert.Equal(Monday.AddDays(-1), TrackerWeek.Days(Wednesday, DayOfWeek.Sunday)[0]);
        Assert.Equal(7, TrackerWeek.Days(Wednesday, DayOfWeek.Monday).Count);
    }

    [Fact]
    public void A_check_is_transparent_until_done_then_full()
    {
        var vitamins = Check("Vitamins");
        vitamins.Color = "#123456";

        Assert.Equal(TrackerDayState.Empty, Day(vitamins, new(null, 0), Monday).State);
        var done = Day(vitamins, new(null, 1), Monday);
        Assert.Equal(TrackerDayState.Done, done.State);
        Assert.Equal("#123456", done.Color);
        Assert.Equal(TrackerDayState.Done, Day(vitamins, new(null, 2), Monday).State); // two entries: still done
    }

    [Fact]
    public void Days_to_come_and_before_the_start_stay_empty()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.StartDate = Wednesday;

        Assert.Equal(TrackerDayState.Empty, Day(coffee, new(null, 0, Limit: 3), Wednesday.AddDays(1)).State);
        Assert.Equal(TrackerDayState.Empty, Day(coffee, new(null, 0, Limit: 3), Monday).State);
        Assert.Equal(TrackerDayState.UnderLimit, Day(coffee, new(null, 1, Limit: 3), Monday).State); // logged anyway
    }

    [Fact]
    public void A_daily_goal_grows_with_the_progress_and_is_met()
    {
        var water = Quantity("Water", "glasses");

        Assert.Equal(TrackerDayState.Empty, Day(water, new(null, 0, Goal: 8), Monday).State);
        var half = Day(water, new(null, 4, Goal: 8), Monday);
        Assert.Equal(TrackerDayState.Progress, half.State);
        Assert.Equal(0.5, half.Progress);
        Assert.Equal(TrackerDayState.Met, Day(water, new(null, 9, Goal: 8), Monday).State);
    }

    [Fact]
    public void A_limit_is_green_under_orange_at_and_red_over()
    {
        var coffee = Quantity("Coffee", "cups");

        var none = Day(coffee, new(null, 0, Limit: 3), Monday);
        Assert.Equal(TrackerDayState.UnderLimit, none.State); // nothing is a success
        Assert.Null(none.Color);
        Assert.Equal(TrackerDayState.UnderLimit, Day(coffee, new(null, 2, Limit: 3), Monday).State);
        Assert.Equal(TrackerDayState.AtLimit, Day(coffee, new(null, 3, Limit: 3), Monday).State);
        Assert.Equal(TrackerDayState.OverLimit, Day(coffee, new(null, 4, Limit: 3), Monday).State);
    }

    [Fact]
    public void A_scale_shows_the_level_color()
    {
        var mood = Mood();

        var day = Day(mood, new(mood.Options[2], 0), Monday);
        Assert.Equal(TrackerDayState.Level, day.State);
        Assert.Equal("#00ff00", day.Color);
        Assert.Equal(TrackerDayState.Empty, Day(mood, new(null, 0), Monday).State);
    }

    [Fact]
    public void A_weekly_objective_shows_its_progress_so_far_on_the_days_logged()
    {
        var run = Check("Run");
        run.Goal = new Goal { Period = GoalPeriod.Week, Target = 2 };
        Entry[] entries = [On(run, Monday.AddDays(-1)), On(run, Monday), On(run, Wednesday)];

        var monday = Day(run, new(null, 1), Monday, entries);
        Assert.Equal(TrackerDayState.Progress, monday.State);
        Assert.Equal(0.5, monday.Progress); // Sunday was last week
        Assert.Equal(TrackerDayState.Empty, Day(run, new(null, 0), Monday.AddDays(1), entries).State);
        Assert.Equal(TrackerDayState.Met, Day(run, new(null, 1), Wednesday, entries).State);
    }

    [Fact]
    public void A_weekly_limit_counts_the_week_so_far()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.Goal = new Goal { Period = GoalPeriod.Week, Metric = GoalMetric.Sum, Target = 3, Direction = GoalDirection.AtMost };
        Entry[] entries = [On(coffee, Monday, 2), On(coffee, Wednesday, 2)];

        Assert.Equal(TrackerDayState.UnderLimit, Day(coffee, new(null, 2), Monday, entries).State);
        Assert.Equal(TrackerDayState.UnderLimit, Day(coffee, new(null, 0), Monday.AddDays(1), entries).State);
        Assert.Equal(TrackerDayState.OverLimit, Day(coffee, new(null, 2), Wednesday, entries).State);
    }
}
