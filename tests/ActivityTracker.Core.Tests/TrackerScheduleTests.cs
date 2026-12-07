using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Check trackers with a plan (#155): the bins on some days, the litter every N days, twice a day.</summary>
public class TrackerScheduleTests
{
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero)); // a Monday
    private readonly TrackerService _sut;

    public TrackerScheduleTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
    }

    private static Activity Planned(string name, Frequency frequency, Action<Schedule>? set = null)
    {
        var tracker = Check(name, frequency);
        tracker.IsTracker = true;
        set?.Invoke(tracker.Schedule);
        return tracker;
    }

    private async Task<Activity> AddAsync(Activity tracker)
    {
        await _sut.EnsureLoadedAsync();
        tracker.IsTracker = true;
        await _sut.SaveActivityAsync(tracker);
        return tracker;
    }

    [Fact]
    public void Without_a_plan_a_tracker_is_there_every_day()
    {
        var coffee = Check("Coffee");
        coffee.IsTracker = true;

        Assert.False(TrackerSchedule.IsScheduled(coffee));
        Assert.True(TrackerSchedule.IsShown(coffee, Monday, []));
        Assert.Equal(1, TrackerSchedule.Required(coffee));
    }

    [Fact]
    public void Some_days_of_the_week_are_due_only_on_those_days()
    {
        var bins = Planned("Bins", Frequency.Weekly, s => s.DaysOfWeek = [DayOfWeek.Tuesday, DayOfWeek.Friday]);

        Assert.False(TrackerSchedule.IsDue(bins, Monday, []));
        Assert.True(TrackerSchedule.IsDue(bins, Monday.AddDays(1), []));
        Assert.True(TrackerSchedule.IsDue(bins, Monday.AddDays(4), []));
        Assert.False(TrackerSchedule.IsShown(bins, Monday, []));
        Assert.True(TrackerSchedule.IsShown(bins, Monday, [On(bins, Monday)])); // checked anyway
    }

    [Fact]
    public void Every_N_days_counts_from_the_last_check_so_a_late_one_stays_due()
    {
        var litter = Planned("Litter", Frequency.EveryNDays, s => s.Interval = 3);
        Entry[] entries = [On(litter, Monday)];

        Assert.False(TrackerSchedule.IsDue(litter, Monday.AddDays(1), entries));
        Assert.False(TrackerSchedule.IsDue(litter, Monday.AddDays(2), entries));
        Assert.True(TrackerSchedule.IsDue(litter, Monday.AddDays(3), entries));
        Assert.True(TrackerSchedule.IsDue(litter, Monday.AddDays(5), entries)); // forgotten: still due

        Entry[] late = [.. entries, On(litter, Monday.AddDays(5))];
        Assert.False(TrackerSchedule.IsDue(litter, Monday.AddDays(7), late));
        Assert.True(TrackerSchedule.IsDue(litter, Monday.AddDays(8), late)); // 3 days after the late check
    }

    [Fact]
    public void Every_N_days_is_due_from_the_start_until_the_first_check()
    {
        var litter = Planned("Litter", Frequency.EveryNDays, s => s.Interval = 3);
        litter.StartDate = Monday;

        Assert.False(TrackerSchedule.IsDue(litter, Monday.AddDays(-1), []));
        Assert.True(TrackerSchedule.IsDue(litter, Monday, []));
        Assert.True(TrackerSchedule.IsDue(litter, Monday.AddDays(1), []));
    }

    [Fact]
    public async Task Today_shows_a_scheduled_tracker_on_its_days_only_and_marks_it_until_done()
    {
        var coffee = await AddAsync(Check("Coffee"));
        var bins = await AddAsync(Planned("Bins", Frequency.Weekly, s => s.DaysOfWeek = [DayOfWeek.Monday]));
        var other = await AddAsync(Planned("Other", Frequency.Weekly, s => s.DaysOfWeek = [DayOfWeek.Sunday]));

        Assert.Equal(["Coffee", "Bins"], _sut.TrackersOn(_sut.Today).Select(t => t.Name));
        Assert.True(_sut.TrackerDueOn(bins, _sut.Today));
        Assert.False(_sut.TrackerDueOn(coffee, _sut.Today)); // no plan: never marked
        Assert.False(_sut.TrackerDueOn(other, _sut.Today));

        await _sut.StepTrackerAsync(bins.Id, +1, wrap: true);
        Assert.False(_sut.TrackerDueOn(bins, _sut.Today));
    }

    [Fact]
    public async Task Twice_a_day_counts_two_checks_then_a_tap_clears_the_day()
    {
        var teeth = await AddAsync(Planned("Teeth", Frequency.Daily, s => s.TimesPerDay = 2));

        await _sut.StepTrackerAsync(teeth.Id, +1, wrap: true);
        var half = _sut.TrackerValueOn(teeth, _sut.Today);
        Assert.Equal((1, 2), (half.Total, half.Goal));
        Assert.False(half.GoalReached);
        Assert.True(_sut.TrackerDueOn(teeth, _sut.Today));

        await _sut.StepTrackerAsync(teeth.Id, +1, wrap: true);
        Assert.True(_sut.TrackerValueOn(teeth, _sut.Today).GoalReached);
        Assert.False(_sut.TrackerDueOn(teeth, _sut.Today));

        await _sut.StepTrackerAsync(teeth.Id, +1); // + stops at the count
        Assert.Equal(2, _sut.TrackerValueOn(teeth, _sut.Today).Total);

        await _sut.StepTrackerAsync(teeth.Id, -1); // − takes one back
        Assert.Equal(1, _sut.TrackerValueOn(teeth, _sut.Today).Total);

        await _sut.StepTrackerAsync(teeth.Id, +1, wrap: true);
        await _sut.StepTrackerAsync(teeth.Id, +1, wrap: true); // done: a tap clears the day
        Assert.True(_sut.TrackerValueOn(teeth, _sut.Today).IsEmpty);
    }

    [Fact]
    public void The_tracker_reminder_skips_a_scheduled_tracker_that_is_not_due()
    {
        var mood = Check("Mood");
        mood.IsTracker = true;
        var bins = Planned("Bins", Frequency.Weekly, s => s.DaysOfWeek = [DayOfWeek.Tuesday]);
        var settings = new TrackerReminderSettings { Enabled = true, Mode = TrackerReminderMode.AtHour, AtHour = 20 };

        Assert.Equal([mood], ReminderCalculator.PendingTrackers([mood, bins], [], settings, Monday.ToDateTime(new TimeOnly(21, 0))));
        Assert.Equal([mood, bins], ReminderCalculator.PendingTrackers([mood, bins], [], settings, Monday.AddDays(1).ToDateTime(new TimeOnly(21, 0))));
    }
}
