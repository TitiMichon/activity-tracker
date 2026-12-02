using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The day squares of the Track tab's week view (#99, #131).</summary>
public class TrackerWeekTests
{
    private static readonly DateOnly Wednesday = Monday.AddDays(2);

    private static TrackerDay Day(Activity t, TrackerValue value, DateOnly date) => TrackerWeek.Day(t, value, date, Wednesday);

    [Fact]
    public void The_week_starts_on_the_chosen_day()
    {
        Assert.Equal(Monday, TrackerWeek.Days(Wednesday, DayOfWeek.Monday)[0]);
        Assert.Equal(Monday.AddDays(-1), TrackerWeek.Days(Wednesday, DayOfWeek.Sunday)[0]);
        Assert.Equal(7, TrackerWeek.Days(Wednesday, DayOfWeek.Monday).Count);
    }

    [Fact]
    public void A_check_is_transparent_or_full()
    {
        var vitamins = Check("Vitamins");
        vitamins.Color = "#123456";

        var none = Day(vitamins, new(null, 0), Monday);
        Assert.Equal(TrackerDayState.Empty, none.State);
        Assert.Equal(0, TrackerWeek.Opacity(none));
        var done = Day(vitamins, new(null, 1), Monday);
        Assert.Equal(TrackerDayState.Done, done.State);
        Assert.Equal("#123456", done.Color);
        Assert.Equal(100, TrackerWeek.Opacity(done));
        Assert.Equal(TrackerDayState.Done, Day(vitamins, new(null, 2, Goal: 3), Monday).State); // present, whatever its target
    }

    [Fact]
    public void A_scale_has_its_level_color_and_no_default_level()
    {
        var mood = Mood();

        var day = Day(mood, new(mood.Options[2], 0), Monday);
        Assert.Equal(TrackerDayState.Level, day.State);
        Assert.Equal("#00ff00", day.Color);
        Assert.Equal(100, TrackerWeek.Opacity(day));
        Assert.Equal(TrackerDayState.Empty, Day(mood, new(null, 0), Monday).State);
    }

    [Fact]
    public void A_quantity_is_as_strong_as_its_daily_goal_with_a_check_once_reached()
    {
        var water = Quantity("Water", "glasses");

        Assert.Equal(TrackerDayState.Empty, Day(water, new(null, 0, Goal: 8), Monday).State);
        var half = Day(water, new(null, 4, Goal: 8), Monday);
        Assert.Equal(TrackerDayState.Progress, half.State);
        Assert.Equal(0.5, half.Progress);
        Assert.Equal(60, TrackerWeek.Opacity(half)); // from a fifth to full
        Assert.Equal(30, TrackerWeek.Opacity(Day(water, new(null, 1, Goal: 8), Monday)));
        var met = Day(water, new(null, 9, Goal: 8), Monday);
        Assert.Equal(TrackerDayState.Met, met.State);
        Assert.Equal(100, TrackerWeek.Opacity(met));
    }

    [Fact]
    public void A_quantity_with_a_limit_is_as_strong_as_its_limit_with_a_cross_once_reached()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.Color = "#6b4423";

        Assert.Equal(TrackerDayState.Empty, Day(coffee, new(null, 0, Limit: 4), Monday).State);
        var one = Day(coffee, new(null, 1, Limit: 4), Monday);
        Assert.Equal(TrackerDayState.Progress, one.State);
        Assert.Equal(0.25, one.Progress);
        Assert.Equal("#6b4423", one.Color); // the tracker's color, not green
        Assert.Equal(TrackerDayState.LimitReached, Day(coffee, new(null, 4, Limit: 4), Monday).State);
        Assert.Equal(TrackerDayState.LimitReached, Day(coffee, new(null, 5, Limit: 4), Monday).State);
    }

    [Fact]
    public void A_quantity_without_goal_or_limit_is_full_once_logged()
    {
        var guitar = Quantity();

        Assert.Equal(TrackerDayState.Empty, Day(guitar, new(null, 0), Monday).State);
        Assert.Equal(TrackerDayState.Done, Day(guitar, new(null, 5), Monday).State);
    }

    [Fact]
    public void Days_to_come_stay_empty()
    {
        var coffee = Quantity("Coffee", "cups");

        Assert.Equal(TrackerDayState.Empty, Day(coffee, new(null, 2, Limit: 3), Wednesday.AddDays(1)).State);
        Assert.Equal(TrackerDayState.Progress, Day(coffee, new(null, 2, Limit: 3), Wednesday).State);
    }
}
