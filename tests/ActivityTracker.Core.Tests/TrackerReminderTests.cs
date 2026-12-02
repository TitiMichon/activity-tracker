using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Tests;

/// <summary>The tracker reminder of Settings (#103): one a day for the active trackers with nothing logged today.</summary>
public class TrackerReminderTests
{
    private static readonly DateOnly Monday = TestData.Monday;

    private static DateTime At(int hour, int minute = 0, int day = 0) => Monday.AddDays(day).ToDateTime(new TimeOnly(hour, minute));

    private static Activity Tracker(string name, bool paused = false)
    {
        var tracker = TestData.Check(name);
        tracker.IsTracker = true;
        tracker.Archived = paused;
        return tracker;
    }

    private static TrackerReminderSettings On(TrackerReminderMode mode = TrackerReminderMode.BeforeEndOfDay, int hoursBefore = 2, int atHour = 20) =>
        new() { Enabled = true, Mode = mode, HoursBefore = hoursBefore, AtHour = atHour };

    [Fact]
    public void The_time_is_some_hours_before_midnight_or_a_set_hour_and_none_when_off()
    {
        Assert.Equal(new TimeOnly(22, 0), ReminderCalculator.TrackerTime(On(hoursBefore: 2)));
        Assert.Equal(new TimeOnly(8, 0), ReminderCalculator.TrackerTime(On(TrackerReminderMode.AtHour, atHour: 8)));
        Assert.Equal(new TimeOnly(1, 0), ReminderCalculator.TrackerTime(On(hoursBefore: 40))); // kept within the day
        Assert.Null(ReminderCalculator.TrackerTime(new TrackerReminderSettings { HoursBefore = 2 }));
        Assert.Null(ReminderCalculator.TrackerTime(null));
    }

    [Fact]
    public void Once_its_time_has_passed_only_the_active_trackers_with_nothing_logged_today_are_reminded()
    {
        var mood = Tracker("Mood");
        var water = Tracker("Water");
        var paused = Tracker("Paused", paused: true);
        var sport = TestData.Check("Sport"); // an activity, not a tracker
        Activity[] all = [mood, water, paused, sport];
        Entry[] entries = [TestData.On(water, Monday), TestData.On(mood, Monday.AddDays(-1))];

        Assert.Empty(ReminderCalculator.PendingTrackers(all, entries, On(), At(21, 59)));
        Assert.Equal([mood], ReminderCalculator.PendingTrackers(all, entries, On(), At(22)));
        Assert.Empty(ReminderCalculator.PendingTrackers(all, entries, new TrackerReminderSettings(), At(23)));
        Assert.Empty(ReminderCalculator.PendingTrackers(all, [.. entries, TestData.On(mood, Monday)], On(), At(23)));
    }

    [Fact]
    public void The_message_names_the_trackers()
    {
        var mood = Tracker("Mood");
        mood.Icon = "";
        var water = Tracker("Water");
        water.Icon = "💧";

        Assert.Equal("Mood, 💧 Water: nothing logged today", ReminderCalculator.TrackerMessage([mood, water]));
    }

    [Fact]
    public void The_next_check_is_today_at_its_time_while_needed_otherwise_tomorrow()
    {
        var mood = Tracker("Mood");
        var settings = On(TrackerReminderMode.AtHour, atHour: 20);

        Assert.Equal(At(20), ReminderCalculator.Next([mood], [], At(9), settings));
        Assert.Equal(At(20, day: 1), ReminderCalculator.Next([mood], [TestData.On(mood, Monday)], At(9), settings)); // logged
        Assert.Equal(At(20, day: 1), ReminderCalculator.Next([mood], [], At(20), settings)); // strictly after now
        Assert.Null(ReminderCalculator.Next([mood], [], At(9), new TrackerReminderSettings()));
        Assert.Null(ReminderCalculator.Next([Tracker("Paused", paused: true)], [], At(9), settings));

        // The earliest of an activity's reminder and the trackers'.
        var stretch = TestData.Check("Stretch", Frequency.Daily);
        stretch.ReminderTime = new TimeOnly(18, 30);
        Assert.Equal(At(18, 30), ReminderCalculator.Next([mood, stretch], [], At(9), settings));
        Assert.Equal(At(20), ReminderCalculator.Next([mood, stretch], [], At(19), settings));
    }

    [Fact]
    public void A_tracker_has_no_reminder_time_of_its_own()
    {
        var mood = Tracker("Mood");
        mood.Schedule = new Schedule { Frequency = Frequency.Daily };
        mood.ReminderTime = new TimeOnly(9, 0);

        Assert.Empty(ReminderCalculator.Pending([mood], [], At(10)));
        Assert.Null(ReminderCalculator.Next([mood], [], At(8)));
    }

    [Fact]
    public void Older_tracker_times_turn_the_shared_reminder_on_at_the_earliest_hour()
    {
        var data = new TrackerData();
        var mood = Tracker("Mood");
        mood.ReminderTime = new TimeOnly(21, 30);
        var water = Tracker("Water");
        water.ReminderTime = new TimeOnly(19, 45);
        var paused = Tracker("Paused", paused: true);
        paused.ReminderTime = new TimeOnly(7, 0);
        var stretch = TestData.Check("Stretch");
        stretch.ReminderTime = new TimeOnly(6, 0);
        data.Activities.AddRange([mood, water, paused, stretch]);

        var upgraded = TrackerJson.Deserialize(TrackerJson.Serialize(data));

        var reminders = upgraded.Settings.TrackerReminders;
        Assert.True(reminders.Enabled);
        Assert.Equal(TrackerReminderMode.AtHour, reminders.Mode);
        Assert.Equal(19, reminders.AtHour);
        Assert.All(upgraded.Activities.Where(a => a.IsTracker), t => Assert.Null(t.ReminderTime));
        Assert.Equal(new TimeOnly(6, 0), upgraded.Activities.Single(a => a.Name == "Stretch").ReminderTime); // activities keep theirs
    }

    [Fact]
    public void Without_older_tracker_times_the_reminder_stays_off_and_reads_back()
    {
        var data = TrackerJson.Deserialize(TrackerJson.Serialize(new TrackerData { Activities = [Tracker("Mood")] }));
        Assert.False(data.Settings.TrackerReminders.Enabled);

        data.Settings.TrackerReminders = On(TrackerReminderMode.AtHour, atHour: 7);
        var back = TrackerJson.Deserialize(TrackerJson.Serialize(data)).Settings.TrackerReminders;
        Assert.Equal((true, TrackerReminderMode.AtHour, 7), (back.Enabled, back.Mode, back.AtHour));

        // Data from before #103 has no such setting.
        Assert.False(TrackerJson.Deserialize("""{"schemaVersion":2,"settings":{"firstDayOfWeek":"Monday"}}""").Settings.TrackerReminders.Enabled);
    }
}
