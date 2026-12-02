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
        Assert.Equal(2, sut.TrackerStatsIn(water, Monday, Monday).Total);
    }

    private static string Podium(Activity t, (DateOnly From, DateOnly To) range, params Entry[] entries) =>
        string.Join(" ", TrackerStats.Podium(t, entries, range.From, range.To, Wednesday).Select(p => $"{p.Place}:{p.Level.Id}x{p.Days}"));

    [Fact]
    public void The_podium_has_the_three_most_common_levels_of_the_range()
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

        var november = TrackerStats.MonthRange(Wednesday);
        Assert.Equal("1:greatx2 2:okx1", Podium(mood, (Monday, Wednesday.AddDays(4)), entries)); // two levels used: two places
        Assert.Equal("1:greatx2 2:okx2 3:mehx1", Podium(mood, november, entries)); // four used: three places, higher first on a tie
        Assert.Equal("1:badx3", Podium(mood, TrackerStats.MonthRange(new DateOnly(2026, 10, 1)), entries)); // October
        Assert.Equal("1:badx3 2:greatx2 3:okx2", Podium(mood, TrackerStats.YearRange(2026), entries));
        Assert.Equal("", Podium(mood, TrackerStats.YearRange(2025), entries));
        Assert.Equal("", Podium(mood, november));
        Assert.Equal("", Podium(Check("Vitamins"), november, On(Check("Vitamins"), Monday)));
    }

    [Fact]
    public void Month_and_year_ranges_cover_their_days()
    {
        Assert.Equal((new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)), TrackerStats.MonthRange(Wednesday));
        Assert.Equal((new DateOnly(2024, 2, 1), new DateOnly(2024, 2, 29)), TrackerStats.MonthRange(new DateOnly(2024, 2, 10)));
        Assert.Equal((new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)), TrackerStats.YearRange(2025));
    }

    [Fact]
    public void Range_stats_count_from_the_first_day_up_to_today()
    {
        var vitamins = Check("Vitamins", start: new DateOnly(2026, 11, 10));
        Entry[] entries = [On(vitamins, new DateOnly(2026, 11, 10)), On(vitamins, Monday), On(vitamins, Monday, hour: 18), On(vitamins, Wednesday)];

        var (from, to) = TrackerStats.MonthRange(Wednesday);
        var november = TrackerStats.For(vitamins, entries, from, to, Wednesday);
        Assert.Equal(StatsPeriod.Custom, november.Period);
        Assert.Equal((new DateOnly(2026, 11, 10), Wednesday), (november.From, november.To)); // from the start, up to today
        Assert.Equal((3, 9), (november.DaysLogged, november.Days));

        var (yearFrom, yearTo) = TrackerStats.YearRange(2026);
        Assert.Equal(9, TrackerStats.For(vitamins, entries, yearFrom, yearTo, Wednesday).Days);

        var october = TrackerStats.MonthRange(new DateOnly(2026, 10, 1));
        var before = TrackerStats.For(vitamins, entries, october.From, october.To, Wednesday);
        Assert.Equal((0, 0), (before.Days, before.DaysLogged)); // all before the tracker
        Assert.Null(before.PerDay);

        var december = TrackerStats.MonthRange(new DateOnly(2026, 12, 1));
        Assert.Equal(0, TrackerStats.For(vitamins, entries, december.From, december.To, Wednesday).Days); // all to come
    }

    [Fact]
    public void Range_stats_of_a_quantity_sum_the_range_and_average_per_day()
    {
        var water = Quantity("Water", "glasses");
        Entry[] entries = [On(water, new DateOnly(2025, 12, 31), 4), On(water, new DateOnly(2026, 10, 30), 5), On(water, new DateOnly(2026, 11, 2), 3), On(water, Monday, 2), On(water, Wednesday, 1)];

        var (from, to) = TrackerStats.MonthRange(Wednesday);
        var november = TrackerStats.For(water, entries, from, to, Wednesday);
        Assert.Equal(6, november.Total);
        Assert.Equal(18, november.Days);
        Assert.Equal(6 / 18.0, november.PerDay!.Value, 6);

        var october = TrackerStats.MonthRange(new DateOnly(2026, 10, 5));
        Assert.Equal(5, TrackerStats.For(water, entries, october.From, october.To, Wednesday).Total);
        var y2025 = TrackerStats.YearRange(2025);
        var year = TrackerStats.For(water, entries, y2025.From, y2025.To, Wednesday);
        Assert.Equal(4, year.Total); // logged before the start: counted from that day
        Assert.Equal(1, year.Days);
    }

    [Fact]
    public void Range_stats_of_a_scale_have_the_dominant_level_of_the_range()
    {
        var mood = Mood();
        Entry[] entries = [On(mood, new DateOnly(2026, 10, 5), optionId: "bad"), On(mood, new DateOnly(2026, 10, 6), optionId: "bad"), On(mood, Monday, optionId: "great")];

        var october = TrackerStats.MonthRange(new DateOnly(2026, 10, 1));
        Assert.Equal("bad", TrackerStats.For(mood, entries, october.From, october.To, Wednesday).Dominant!.Id);
        var november = TrackerStats.MonthRange(Wednesday);
        Assert.Equal("great", TrackerStats.For(mood, entries, november.From, november.To, Wednesday).Dominant!.Id);
    }

    [Fact]
    public async Task A_scale_level_is_set_or_cleared_on_a_past_day()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        var sut = new TrackerService(EmptyStore(), time);
        await sut.EnsureLoadedAsync();
        var mood = Mood();
        mood.IsTracker = true;
        await sut.SaveActivityAsync(mood);
        var sunday = Monday.AddDays(-1);

        await sut.SetTrackerLevelAsync(mood.Id, "ok", sunday);
        await sut.SetTrackerLevelAsync(mood.Id, "great", sunday);

        Assert.Equal("great", sut.TrackerValueOn(mood, sunday).Level!.Id);
        Assert.Single(sut.EntriesOn(sunday, mood.Id)); // one level per day
        Assert.True(sut.TrackerValueOn(mood, Monday).IsEmpty);

        await sut.SetTrackerLevelAsync(mood.Id, null, sunday);
        Assert.True(sut.TrackerValueOn(mood, sunday).IsEmpty);
    }
}
