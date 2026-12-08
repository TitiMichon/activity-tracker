using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The + and − of a quantity activity on Today's list (#132).</summary>
public class ActivityStepTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public ActivityStepTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(EmptyStore(), _time);
    }

    private async Task<Activity> AddAsync(Activity activity)
    {
        await _sut.EnsureLoadedAsync();
        await _sut.SaveActivityAsync(activity);
        return activity;
    }

    private async Task<Activity> GuitarAsync(double? step = 30, int timesPerDay = 1)
    {
        var guitar = Quantity();
        guitar.DefaultValue = step;
        guitar.Schedule = new Schedule { Frequency = Frequency.Daily, TimesPerDay = timesPerDay };
        return await AddAsync(guitar);
    }

    private double[] Values(Activity a) => [.. _sut.EntriesOn(Monday, a.Id).Select(e => e.Value ?? 0)];

    [Fact]
    public async Task Plus_logs_the_step_then_adds_it_to_the_same_entry()
    {
        var guitar = await GuitarAsync();

        await _sut.StepActivityAsync(guitar.Id, 1);
        Assert.Equal([30], Values(guitar));
        Assert.True(_sut.ProgressOn(guitar, Monday).IsDone);

        await _sut.StepActivityAsync(guitar.Id, 1);
        Assert.Equal([60], Values(guitar)); // one session of 60 min, not two of 30
        Assert.Equal(60, _sut.TotalOn(guitar, Monday));
        Assert.Equal(new DateTime(2026, 11, 16, 9, 30, 0), _sut.EntriesOn(Monday, guitar.Id).Single().Timestamp);
    }

    [Fact]
    public async Task Minus_takes_a_step_off_and_removes_the_entry_below_one_step()
    {
        var guitar = await GuitarAsync();
        await _sut.StepActivityAsync(guitar.Id, 1);
        await _sut.StepActivityAsync(guitar.Id, 1);

        await _sut.StepActivityAsync(guitar.Id, -1);
        Assert.Equal([30], Values(guitar));

        Assert.Null(await _sut.StepActivityAsync(guitar.Id, -1));
        Assert.Empty(Values(guitar));

        Assert.Null(await _sut.StepActivityAsync(guitar.Id, -1)); // nothing left to remove
        Assert.Empty(_sut.Entries);
    }

    [Fact]
    public async Task Minus_on_an_exact_value_keeps_what_is_left_over_a_step()
    {
        var guitar = await GuitarAsync();
        var entry = (await _sut.StepActivityAsync(guitar.Id, 1))!;
        entry.Value = 45; // typed in the entry editor
        await _sut.SaveEntryAsync(entry);

        await _sut.StepActivityAsync(guitar.Id, -1);
        Assert.Equal([15], Values(guitar));

        await _sut.StepActivityAsync(guitar.Id, -1);
        Assert.Empty(Values(guitar));
    }

    [Fact]
    public async Task Several_times_a_day_logs_one_entry_per_step_until_reached()
    {
        var water = await GuitarAsync(step: 1, timesPerDay: 3);

        for (var i = 0; i < 4; i++)
        {
            await _sut.StepActivityAsync(water.Id, 1);
        }

        Assert.Equal([1, 1, 2], Values(water));
        Assert.Equal("Done ✓", _sut.ProgressOn(water, Monday).Text);

        await _sut.StepActivityAsync(water.Id, -1);
        await _sut.StepActivityAsync(water.Id, -1);
        Assert.Equal([1, 1], Values(water));
        Assert.Equal("2 / 3", _sut.ProgressOn(water, Monday).Text);
    }

    [Fact]
    public async Task Without_a_step_one_is_added()
    {
        var pages = await GuitarAsync(step: null);

        await _sut.StepActivityAsync(pages.Id, 1);
        await _sut.StepActivityAsync(pages.Id, 1);

        Assert.Equal([2], Values(pages));
        Assert.Equal(1, TrackerService.StepOf(pages));
    }

    [Fact]
    public async Task Decimal_steps_do_not_drift()
    {
        var run = await GuitarAsync(step: 0.1);

        for (var i = 0; i < 3; i++)
        {
            await _sut.StepActivityAsync(run.Id, 1);
        }

        Assert.Equal([0.3], Values(run));
    }

    [Fact]
    public async Task Only_today_changes()
    {
        var guitar = await GuitarAsync();
        await _sut.LogAsync(guitar.Id, 30, at: Monday.AddDays(-1).ToDateTime(new TimeOnly(18, 0)));

        await _sut.StepActivityAsync(guitar.Id, 1);
        await _sut.StepActivityAsync(guitar.Id, -1);
        await _sut.StepActivityAsync(guitar.Id, -1);

        Assert.Equal(30, Assert.Single(_sut.Entries).Value);
    }

    [Fact]
    public async Task Check_and_scale_activities_have_no_step()
    {
        var sport = await AddAsync(Check());

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.StepActivityAsync(sport.Id, 1));
    }

    [Fact]
    public void Activity_templates_are_quantities_with_a_step()
    {
        var offered = ActivityTemplates.All.Where(t => !ActivityTemplates.TrackerKeys.Contains(t.Key) && !ActivityTemplates.SpecialKeys.Contains(t.Key))
            .Select(t => t.Create(Monday)).ToList(); // not Steps: counted by the phone (#198)

        Assert.NotEmpty(offered);
        Assert.All(offered, a =>
        {
            Assert.Equal(ActivityKind.Quantity, a.Kind);
            Assert.True(a.DefaultValue > 0, a.Name);
            Assert.Empty(ActivityValidator.Validate(a));
        });
        var sport = ActivityTemplates.Create("sport", Monday);
        Assert.Equal(("min", 30d), (sport.Unit, sport.DefaultValue!.Value));
        Assert.Equal(GoalMetric.Count, sport.Goal!.Metric);
    }
}
