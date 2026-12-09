using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>Events in the calendar, with their to-dos in Today (#248).</summary>
public class EventViewTests : WebTestBase
{
    [Fact]
    public void An_event_made_in_the_day_panel_shows_in_the_calendar()
    {
        var panel = Render<DayPanel>(p => p.Add(d => d.Date, Today.AddDays(2)));

        panel.Find("[data-testid=day-panel-add-event]").Click();
        panel.Find("[data-testid=event-title]").Change("Préfecture");
        panel.Find("[data-testid=event-todo-new]").Change("Print the documents");
        panel.Find("form.event-todo-add").Submit();
        panel.Find("[data-testid=event-todo-when]").Change("2");
        panel.Find("[data-testid=event-save]").Click();

        var ev = Assert.Single(Tracker.Events);
        Assert.Equal(("Préfecture", Today.AddDays(2), 2), (ev.Title, ev.Date, ev.Todos.Single().DaysBefore));
        Assert.Empty(panel.FindAll("[data-testid=event-editor]"));
        Assert.Contains("Préfecture", panel.Find("[data-testid=day-panel-event]").TextContent);

        var month = Render<CalendarPage>();
        var day = month.FindAll(".month-day").First(d => d.GetAttribute("data-date") == Today.AddDays(2).ToString("yyyy-MM-dd"));
        Assert.NotNull(day.QuerySelector("[data-testid=calendar-event]"));
        Assert.Contains("events: Préfecture", day.GetAttribute("aria-label"));
    }

    [Fact]
    public void An_event_can_have_an_end_time_and_come_back_on_chosen_days()
    {
        var panel = Render<DayPanel>(p => p.Add(d => d.Date, Today));

        panel.Find("[data-testid=day-panel-add-event]").Click();
        Assert.Null(panel.Find("[data-testid=event-title]").GetAttribute("placeholder")); // no example text (#256)
        Assert.Null(panel.Find("[data-testid=event-todo-new]").GetAttribute("placeholder"));
        Assert.Empty(panel.FindAll("[data-testid=event-end]")); // an end only after a start
        panel.Find("[data-testid=event-title]").Change("Drawing");
        panel.Find("[data-testid=event-time]").Change("18:00");
        panel.Find("[data-testid=event-end]").Change("20:00");
        panel.Find("[data-testid=event-repeat]").Change(nameof(EventRepeat.EveryDays));
        Assert.Equal("true", panel.Find($"[data-testid=event-days] [aria-label={Today.DayOfWeek}]").GetAttribute("aria-pressed"));
        var other = Today.DayOfWeek == DayOfWeek.Wednesday ? DayOfWeek.Friday : DayOfWeek.Wednesday;
        panel.Find($"[data-testid=event-days] [aria-label={other}]").Click();
        panel.Find("[data-testid=event-save]").Click();

        var ev = Assert.Single(Tracker.Events);
        Assert.Equal((new TimeOnly(18, 0), new TimeOnly(20, 0), EventRepeat.EveryDays), (ev.Time, ev.EndTime, ev.Repeat));
        Assert.Equal(new[] { Today.DayOfWeek, other }.Order(), ev.Days);
        Assert.Contains("18:00–20:00", panel.Find("[data-testid=day-panel-event]").TextContent);
    }

    [Fact]
    public void Its_to_do_is_in_today_in_its_color_with_the_days_left()
    {
        Sync(Tracker.SaveEventAsync(new CalendarEvent
        {
            Title = "Préfecture", Date = Today.AddDays(2), Color = "#123456",
            Todos = [new EventTodo { Title = "Print the documents", DaysBefore = 2 }],
        }));

        var card = Render<TodoCard>(p => p.Add(c => c.List, Tracker.GetList(TodoList.TodayId)!).Add(c => c.TestId, "day-todo").Add(c => c.Prefix, "day"));

        var row = card.Find("[data-testid=day-task]");
        Assert.Contains("Print the documents", row.TextContent);
        Assert.Contains("--lc:#123456", row.GetAttribute("style"));
        Assert.Equal("2d", card.Find("[data-testid=task-countdown]").TextContent);
    }
}
