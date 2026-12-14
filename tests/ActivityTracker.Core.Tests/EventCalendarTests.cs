using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Events in the calendar, repeating, with their to-dos in Today (#248).</summary>
public class EventCalendarTests
{
    private static readonly DateTime Now = Monday.ToDateTime(new TimeOnly(9, 0));

    private static CalendarEvent Prefecture(DateOnly date) => new()
    {
        Title = "Préfecture",
        Date = date,
        Todos = [new EventTodo { Title = "Print the documents", DaysBefore = 2 }, new EventTodo { Title = "ID card" }],
    };

    [Fact]
    public void Repeating_events_come_back_every_week_month_or_year()
    {
        var weekly = new CalendarEvent { Date = Monday, Repeat = EventRepeat.EveryWeek };
        var birthday = new CalendarEvent { Date = new DateOnly(2024, 2, 29), Repeat = EventRepeat.EveryYear };
        var monthly = new CalendarEvent { Date = new DateOnly(2026, 1, 31), Repeat = EventRepeat.EveryMonth };

        Assert.Equal([Monday, Monday.AddDays(7), Monday.AddDays(14)], EventCalendar.Occurrences(weekly, Monday.AddDays(-7), Monday.AddDays(20)));
        Assert.True(EventCalendar.OccursOn(birthday, new DateOnly(2027, 2, 28))); // the 28th when there's no 29th
        Assert.True(EventCalendar.OccursOn(birthday, new DateOnly(2028, 2, 29)));
        Assert.True(EventCalendar.OccursOn(monthly, new DateOnly(2026, 4, 30)));
        Assert.False(EventCalendar.OccursOn(new CalendarEvent { Date = Monday }, Monday.AddDays(7)));
    }

    [Fact]
    public void An_event_saved_with_the_removed_every_days_comes_back_every_week()
    {
        var old = TrackerJson.Deserialize("""{"events":[{"title":"Drawing","date":"2026-11-16","repeat":"EveryDays","days":["Monday","Wednesday"]}]}""");

        var ev = Assert.Single(old.Events);
        Assert.Equal([Monday, Monday.AddDays(7)], EventCalendar.Occurrences(ev, Monday, Monday.AddDays(10)));
    }

    [Fact]
    public void Its_to_dos_come_in_today_on_their_day_and_once()
    {
        var data = new TrackerData { Events = [Prefecture(Monday.AddDays(3))] };

        Assert.False(EventCalendar.Update(data, Monday, Now)); // 3 days before: nothing yet
        Assert.True(EventCalendar.Update(data, Monday.AddDays(1), Now));
        var print = Assert.Single(data.Tasks);
        Assert.Equal(("Print the documents", Monday.AddDays(1), Monday.AddDays(3)), (print.Title, print.DueDate, print.EventDate));
        Assert.Contains(print, TodayTasks.For(data.Tasks, Monday.AddDays(1)));
        Assert.Equal(2, EventCalendar.DaysLeft(print, Monday.AddDays(1)));

        Assert.False(EventCalendar.Update(data, Monday.AddDays(1), Now)); // again: nothing more
        EventCalendar.Update(data, Monday.AddDays(3), Now);
        Assert.Equal(2, data.Tasks.Count);
    }

    [Fact]
    public void Two_devices_give_the_same_item()
    {
        var ev = Prefecture(Monday);
        var one = new TrackerData { Events = [ev] };
        var two = new TrackerData { Events = [ev] };

        EventCalendar.Update(one, Monday, Now);
        EventCalendar.Update(two, Monday, Now);

        Assert.Equal(one.Tasks.Select(t => t.Id), two.Tasks.Select(t => t.Id));
    }

    [Fact]
    public void Its_to_dos_leave_today_once_the_event_is_over()
    {
        var data = new TrackerData { Events = [Prefecture(Monday)] };
        EventCalendar.Update(data, Monday, Now);

        Assert.Empty(TodayTasks.For(data.Tasks, Monday.AddDays(1)));
    }

    [Fact]
    public void Moving_or_deleting_the_event_takes_its_open_to_dos_and_keeps_the_done_ones()
    {
        var ev = Prefecture(Monday);
        var data = new TrackerData { Events = [ev] };
        EventCalendar.Update(data, Monday, Now);
        data.Tasks[0].DoneAt = Now;

        ev.Date = Monday.AddDays(10);
        EventCalendar.Update(data, Monday, Now);

        Assert.Equal([data.Tasks[0].Title], data.Tasks.Select(t => t.Title));
        Assert.True(data.Tasks[0].IsDone);
    }

    [Fact]
    public void A_repeating_event_brings_its_to_dos_each_time()
    {
        var drawing = new CalendarEvent { Title = "Drawing", Date = Monday, Repeat = EventRepeat.EveryWeek, Todos = [new EventTodo { Title = "Sketchbook" }] };
        var data = new TrackerData { Events = [drawing] };

        EventCalendar.Update(data, Monday, Now);
        data.Tasks[0].DoneAt = Now;
        EventCalendar.Update(data, Monday.AddDays(7), Now);

        Assert.Equal(2, data.Tasks.Count);
        Assert.False(data.Tasks[1].IsDone);
        Assert.Equal(Monday.AddDays(7), data.Tasks[1].EventDate);
    }

    [Fact]
    public void Every_to_do_done_by_the_day_gives_xp_and_no_coin()
    {
        var data = new TrackerData { Events = [Prefecture(Monday.AddDays(2))] };
        EventCalendar.Update(data, Monday, Now);
        data.Tasks[0].DoneAt = Now;
        Assert.DoesNotContain(Rewards.Compute(data, Monday), r => r.Source == RewardSource.EventReady); // the ID card isn't there yet

        EventCalendar.Update(data, Monday.AddDays(2), Now);
        data.Tasks[1].DoneAt = Monday.AddDays(2).ToDateTime(new TimeOnly(8, 0));

        var ready = Assert.Single(Rewards.Compute(data, Monday.AddDays(2)), r => r.Source == RewardSource.EventReady);
        Assert.Equal((Monday.AddDays(2), 0, Rewards.EventReadyXp), (ready.Date, ready.Gold, ready.Xp)); // XP only (#265)
        var todo = Assert.Single(Rewards.Compute(data, Monday.AddDays(2)), r => r.Source == RewardSource.Todo && r.Date == Monday.AddDays(2));
        Assert.Equal(Rewards.EventTodoWeight * Rewards.TodoXp, todo.Xp); // the ID card counts double
    }

    [Fact]
    public void The_next_event_is_todays_until_it_is_over_then_the_coming_days()
    {
        // For the summary widget (#346), at 9:00 on Monday.
        var past = new CalendarEvent { Title = "Breakfast", Date = Monday, Time = new TimeOnly(8, 0) };
        var running = new CalendarEvent { Title = "Meeting", Date = Monday, Time = new TimeOnly(8, 30), EndTime = new TimeOnly(10, 0) };
        var later = new CalendarEvent { Title = "Dentist", Date = Monday.AddDays(3), Time = new TimeOnly(14, 0) };
        var weekly = new CalendarEvent { Title = "Drawing", Date = Monday.AddDays(-5), Repeat = EventRepeat.EveryWeek };

        Assert.Equal((running, Monday), EventCalendar.Next([past, running, later], Now));
        Assert.Equal((later, Monday.AddDays(3)), EventCalendar.Next([past, later], Now));
        Assert.Equal((weekly, Monday.AddDays(2)), EventCalendar.Next([past, later, weekly], Now));
        Assert.Null(EventCalendar.Next([later], Now, days: 2));
        Assert.Equal(Monday, EventCalendar.Next([new CalendarEvent { Title = "All day", Date = Monday }], Now)?.Date); // a whole day lasts the day
    }
}
