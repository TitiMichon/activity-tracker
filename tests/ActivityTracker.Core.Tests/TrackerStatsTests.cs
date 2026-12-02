using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The Track tab's stats and heatmaps of a tracker (#100). Today is Wednesday 18 Nov 2026.</summary>
public class TrackerStatsTests
{
    private static readonly DateOnly Wednesday = Monday.AddDays(2);

    private static TrackerPeriodStats Stats(Activity t, StatsPeriod period, params Entry[] entries) =>
        TrackerStats.For(t, entries, period, Wednesday, DayOfWeek.Monday);

    [Fact]
    public void Periods_run_up_to_today_from_the_week_the_month_or_the_start()
    {
        var first = new DateOnly(2026, 9, 1);

        Assert.Equal((Monday, Wednesday), TrackerStats.Range(StatsPeriod.Week, first, Wednesday, DayOfWeek.Monday));
        Assert.Equal((new DateOnly(2026, 11, 1), Wednesday), TrackerStats.Range(StatsPeriod.Month, first, Wednesday, DayOfWeek.Monday));
        Assert.Equal((first, Wednesday), TrackerStats.Range(StatsPeriod.Lifetime, first, Wednesday, DayOfWeek.Monday));
        Assert.Equal((Wednesday, Wednesday), TrackerStats.Range(StatsPeriod.Month, Wednesday, Wednesday, DayOfWeek.Monday)); // started today
    }

    [Fact]
    public void A_check_counts_the_days_done_out_of_the_days()
    {
        var vitamins = Check("Vitamins", start: new DateOnly(2026, 11, 10));
        Entry[] entries = [On(vitamins, new DateOnly(2026, 11, 10)), On(vitamins, Monday), On(vitamins, Monday, hour: 18), On(vitamins, Wednesday)];

        var week = Stats(vitamins, StatsPeriod.Week, entries);
        Assert.Equal((2, 3), (week.DaysLogged, week.Days)); // two entries on Monday: one day
        var lifetime = Stats(vitamins, StatsPeriod.Lifetime, entries);
        Assert.Equal((3, 9), (lifetime.DaysLogged, lifetime.Days));
    }

    [Fact]
    public void A_quantity_sums_its_values()
    {
        var water = Quantity("Water", "glasses");
        Entry[] entries = [On(water, new DateOnly(2026, 10, 30), 5), On(water, new DateOnly(2026, 11, 2), 3), On(water, Monday, 2), On(water, Wednesday, 1)];

        Assert.Equal(3, Stats(water, StatsPeriod.Week, entries).Total);
        Assert.Equal(6, Stats(water, StatsPeriod.Month, entries).Total);
        Assert.Equal(11, Stats(water, StatsPeriod.Lifetime, entries).Total);
    }

    [Fact]
    public void A_scale_has_its_most_frequent_and_average_level()
    {
        var mood = Mood();
        Entry[] entries =
        [
            On(mood, Monday, optionId: "bad"),
            On(mood, Monday, optionId: "great", hour: 20), // the day's last level counts
            On(mood, Monday.AddDays(1), optionId: "ok"),
            On(mood, Wednesday, optionId: "great"),
        ];

        var week = Stats(mood, StatsPeriod.Week, entries);
        Assert.Equal("great", week.Dominant!.Id);
        Assert.Equal((5 + 3 + 5) / 3.0, week.Average);
        Assert.Equal("great", week.AverageLevel!.Id);

        var tie = Stats(mood, StatsPeriod.Week, On(mood, Monday, optionId: "bad"), On(mood, Wednesday, optionId: "ok"));
        Assert.Equal("ok", tie.Dominant!.Id); // the higher one
        Assert.Null(Stats(mood, StatsPeriod.Week).Dominant);
    }

    [Fact]
    public void The_lifetime_starts_at_the_first_entry_when_it_is_before_the_start()
    {
        var vitamins = Check("Vitamins", start: Wednesday);

        Assert.Equal(1, Stats(vitamins, StatsPeriod.Lifetime).Days);
        Assert.Equal(3, Stats(vitamins, StatsPeriod.Lifetime, On(vitamins, Monday)).Days);
    }

    [Fact]
    public void The_month_heatmap_has_the_days_of_the_month()
    {
        var water = Quantity("Water", "glasses");

        var map = TrackerStats.Month(water, [On(water, Monday, 3)], Wednesday, DayOfWeek.Monday, Wednesday);

        Assert.Equal(30, map.Cells.Count());
        Assert.Equal(new DateOnly(2026, 11, 1), map.Cells.First().Date);
        Assert.Equal(3, map.Cells.Single(c => c.Date == Monday).Value);
    }

    [Fact]
    public void Week_averages_cover_the_weeks_of_the_year_up_to_today()
    {
        var water = Quantity("Water", "glasses");
        Entry[] entries = [On(water, Monday, 7), On(water, Monday.AddDays(-7), 14), On(water, Monday.AddDays(-1), 7)];

        var weeks = TrackerStats.WeekAverages(water, entries, 2026, DayOfWeek.Monday, Wednesday);

        Assert.Equal(new DateOnly(2026, 1, 5), weeks[0].Date); // the first week starting in 2026
        Assert.All(weeks, w => Assert.Equal(DayOfWeek.Monday, w.Date.DayOfWeek));
        Assert.Equal(52, weeks.Count);
        var last = weeks.Single(w => w.Date == Monday);
        Assert.Equal(7 / 3.0, last.Value, 6); // three days so far
        Assert.Equal(3, weeks.Single(w => w.Date == Monday.AddDays(-7)).Value); // 21 over 7 days
        Assert.Equal(HeatmapBuilder.MaxLevel, weeks.Single(w => w.Date == Monday.AddDays(-7)).Level);
        Assert.False(weeks.Single(w => w.Date == Monday.AddDays(7)).InRange);
    }

    [Fact]
    public void Week_averages_of_a_scale_take_the_closest_level_color()
    {
        var mood = Mood();
        Entry[] entries = [On(mood, Monday, optionId: "great"), On(mood, Wednesday, optionId: "ok")];

        var week = TrackerStats.WeekAverages(mood, entries, 2026, DayOfWeek.Monday, Wednesday).Single(w => w.Date == Monday);

        Assert.Equal(4, week.Value);
        Assert.Contains(week.Color, new[] { "#ffff00", "#00ff00" });
        Assert.Equal(HeatmapBuilder.MaxLevel, week.Level);
    }

    [Fact]
    public async Task Activity_entries_leave_the_trackers_out()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        var sut = new TrackerService(EmptyStore(), time);
        await sut.EnsureLoadedAsync();
        var sport = Check("Sport");
        var water = Quantity("Water", "glasses");
        water.IsTracker = true;
        await sut.SaveActivityAsync(sport);
        await sut.SaveActivityAsync(water);
        await sut.LogAsync(sport.Id);
        await sut.LogAsync(water.Id, 2);

        Assert.Equal([sport.Id], sut.ActivityEntries().Select(e => e.ActivityId));
        Assert.Equal(["Sport"], sut.PlannedActivities.Select(a => a.Name));
        Assert.Equal(2, sut.TrackerStatsOf(water)[(int)StatsPeriod.Week].Total);
    }

    private static string Podium(Activity t, StatsPeriod period, params Entry[] entries) =>
        string.Join(" ", TrackerStats.Podium(t, entries, period, Wednesday, DayOfWeek.Monday).Select(p => $"{p.Place}:{p.Level.Id}x{p.Days}"));

    [Fact]
    public void The_podium_has_the_three_most_common_levels_of_the_period()
    {
        var mood = Mood();
        mood.Options.Add(new ActivityOption { Id = "meh", Label = "", Icon = "🫤", Color = "#888888", Score = 2 });
        Entry[] entries =
        [
            On(mood, new DateOnly(2026, 10, 20), optionId: "bad"), // last month
            On(mood, new DateOnly(2026, 10, 21), optionId: "bad"),
            On(mood, new DateOnly(2026, 10, 22), optionId: "bad"),
            On(mood, new DateOnly(2026, 11, 2), optionId: "meh"),
            On(mood, new DateOnly(2026, 11, 3), optionId: "ok"),
            On(mood, Monday, optionId: "bad"),
            On(mood, Monday, optionId: "great", hour: 20), // the day's last level counts
            On(mood, Monday.AddDays(1), optionId: "great"),
            On(mood, Wednesday, optionId: "ok"),
        ];

        Assert.Equal("1:greatx2 2:okx1", Podium(mood, StatsPeriod.Week, entries)); // two levels used: two places
        Assert.Equal("1:greatx2 2:okx2 3:mehx1", Podium(mood, StatsPeriod.Month, entries)); // four used: three places, higher first on a tie
        Assert.Equal("1:badx3 2:greatx2 3:okx2", Podium(mood, StatsPeriod.Lifetime, entries));
        Assert.Equal("", Podium(mood, StatsPeriod.Week));
        Assert.Equal("", Podium(Check("Vitamins"), StatsPeriod.Week, On(Check("Vitamins"), Monday)));
    }
}
