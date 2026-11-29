using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

public class WeekHourBuilderTests
{
    private static Entry At(Activity activity, DateOnly date, int hour, int minute = 30) => new()
    {
        ActivityId = activity.Id,
        Timestamp = date.ToDateTime(new TimeOnly(hour, minute)),
    };

    [Fact]
    public void Grid_has_seven_rows_of_24_hours_starting_on_the_first_day_of_week()
    {
        var map = WeekHourBuilder.Build(null, [], Monday.AddDays(-30), Monday, DayOfWeek.Sunday);

        Assert.Equal(7, map.Days.Count);
        Assert.All(map.Days, d => Assert.Equal(24, d.Length));
        Assert.Equal(DayOfWeek.Sunday, map.Days[0][0].Day);
        Assert.Equal(DayOfWeek.Saturday, map.Days[6][0].Day);
        Assert.Equal(23, map.Days[0][23].Hour);
        Assert.Equal(0, map.Max);
        Assert.Null(map.Peak);
        Assert.Null(map.BusiestDay);
    }

    [Fact]
    public void Entries_are_counted_in_their_weekday_and_hour()
    {
        var a = Check();
        var tuesday = Monday.AddDays(1);
        var entries = new[]
        {
            At(a, tuesday, 19, 5),
            At(a, tuesday, 19, 55),
            At(a, tuesday.AddDays(-7), 19),
            At(a, Monday, 7),
        };

        var map = WeekHourBuilder.Build(a, entries, Monday.AddDays(-30), Monday.AddDays(1), DayOfWeek.Monday);

        var slot = map.Days[1][19];
        Assert.Equal(DayOfWeek.Tuesday, slot.Day);
        Assert.Equal(3, slot.Count);
        Assert.Equal(HeatmapBuilder.MaxLevel, slot.Level);
        Assert.Equal(1, map.Days[0][7].Count);
        Assert.Equal(2, map.Days[0][7].Level);
        Assert.Equal(4, map.TotalEntries);
        Assert.Equal(slot, map.Peak);
        Assert.Equal(DayOfWeek.Tuesday, map.BusiestDay);
        Assert.Equal("Tue 19:00–20:00", WeekHourBuilder.SlotLabel(slot));
    }

    [Fact]
    public void Only_the_period_and_the_activity_count()
    {
        var a = Check();
        var b = Check("Chess");
        var entries = new[]
        {
            At(a, Monday, 9),
            At(a, Monday.AddDays(-10), 9), // before the period
            At(a, Monday.AddDays(1), 9),   // after the period
            At(b, Monday, 9),
        };

        var one = WeekHourBuilder.Build(a, entries, Monday.AddDays(-7), Monday, DayOfWeek.Monday);
        var all = WeekHourBuilder.Build(null, entries, Monday.AddDays(-7), Monday, DayOfWeek.Monday);

        Assert.Equal(1, one.TotalEntries);
        Assert.Equal(2, all.TotalEntries);
        Assert.Equal(2, all.Days[0][9].Count);
    }

    [Fact]
    public void Entries_at_midnight_have_no_time_and_are_counted_apart()
    {
        var a = Check();
        var entries = new[]
        {
            new Entry { ActivityId = a.Id, Timestamp = Monday.ToDateTime(TimeOnly.MinValue) },
            new Entry { ActivityId = a.Id, Timestamp = Monday.ToDateTime(new TimeOnly(0, 0, 1)) },
        };

        var map = WeekHourBuilder.Build(a, entries, Monday, Monday, DayOfWeek.Monday);

        Assert.Equal(1, map.Untimed);
        Assert.Equal(1, map.TotalEntries);
        Assert.Equal(1, map.Days[0][0].Count);
        Assert.False(WeekHourBuilder.HasTime(entries[0]));
        Assert.True(WeekHourBuilder.HasTime(entries[1]));
    }

    [Fact]
    public void Values_options_and_limits_do_not_change_the_count()
    {
        var guitar = Quantity();
        var mood = Mood();
        var coffee = Check("Coffee");
        coffee.Goal = new Goal { Target = 1, Period = GoalPeriod.Day, Direction = GoalDirection.AtMost };
        var entries = new[]
        {
            new Entry { ActivityId = guitar.Id, Timestamp = Monday.ToDateTime(new TimeOnly(18, 10)), Value = 90 },
            new Entry { ActivityId = mood.Id, Timestamp = Monday.ToDateTime(new TimeOnly(18, 20)), OptionId = "great" },
            new Entry { ActivityId = coffee.Id, Timestamp = Monday.ToDateTime(new TimeOnly(18, 30)) },
            new Entry { ActivityId = coffee.Id, Timestamp = Monday.ToDateTime(new TimeOnly(18, 40)) },
        };

        Assert.Equal(1, WeekHourBuilder.Build(guitar, entries, Monday, Monday, DayOfWeek.Monday).Days[0][18].Count);
        Assert.Equal(1, WeekHourBuilder.Build(mood, entries, Monday, Monday, DayOfWeek.Monday).Days[0][18].Count);
        Assert.Equal(2, WeekHourBuilder.Build(coffee, entries, Monday, Monday, DayOfWeek.Monday).Days[0][18].Count);
        Assert.Equal(4, WeekHourBuilder.Build(null, entries, Monday, Monday, DayOfWeek.Monday).Days[0][18].Count);
    }
}
