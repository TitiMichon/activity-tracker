using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The calendar rework (#115): Week and Month only, and the day panel a tap on a day opens.</summary>
public class DayPanelTests : WebTestBase
{
    private static readonly DateOnly Friday = Today.AddDays(-3);

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<CalendarPage> RenderCalendar(string query)
    {
        Nav.NavigateTo("calendar?" + query);
        return Render<CalendarPage>();
    }

    [Fact]
    public void The_calendar_has_week_and_month_and_this_week_or_month()
    {
        var cut = RenderCalendar("view=week");

        var views = cut.FindAll(".segmented button").Select(b => b.TextContent.Trim()).ToList();
        Assert.Equal(["Week", "Month"], views); // the heatmap is in the Activities tab (#119)
        Assert.Equal("This week", cut.Find("[data-testid=calendar-current]").TextContent);

        cut = RenderCalendar("view=month");
        Assert.Equal("This month", cut.Find("[data-testid=calendar-current]").TextContent);
    }

    [Fact]
    public void A_tap_on_a_week_day_opens_its_panel()
    {
        var cut = RenderCalendar("view=week&date=2026-11-16");

        cut.Find("[data-testid=week-day][data-date='2026-11-18']").Click();

        Assert.Contains("day=2026-11-18", Nav.Uri);
        Assert.Contains("view=week", Nav.Uri);
    }

    [Fact]
    public void The_panel_shows_activities_first_then_trackers_then_the_note()
    {
        var sport = Add(Check("Sport"));
        var daily = Add(Check("Read", Frequency.Daily));
        var mood = AddTemplate("mood");
        Sync(Tracker.LogAsync(sport.Id, at: Friday.ToDateTime(new TimeOnly(18, 0))));

        var cut = RenderCalendar("view=month&day=2026-11-13");

        var panel = cut.Find("[data-testid=day-panel]");
        Assert.Equal("Friday 13 November", panel.QuerySelector("h2")!.TextContent);
        Assert.Contains("Sport", cut.Find("[data-testid=day-panel-activity]").TextContent);
        Assert.Contains(daily.Name, cut.Find("[data-testid=day-panel-planned]").TextContent);
        Assert.Contains(mood.Name, cut.Find("[data-testid=day-panel-tracker]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=entry-list]")); // no log any more
        var order = panel.Children.Select(c => c.ClassName ?? c.TagName.ToLowerInvariant()).ToList();
        Assert.True(order.IndexOf("dp-activities") < order.IndexOf("dp-trackers"));
        Assert.Equal("input dp-note", order[^1]);
    }

    [Fact]
    public void An_old_day_link_opens_the_month_with_the_day_panel()
    {
        var cut = RenderCalendar("view=day&date=2026-11-13");

        Assert.NotNull(cut.Find("[data-testid=month-view]"));
        Assert.Equal("2026-11-13", cut.Find("[data-testid=day-panel]").GetAttribute("data-date"));
    }

    [Fact]
    public void A_tap_on_a_done_activity_opens_its_entry()
    {
        var sport = Add(Check("Sport"));
        Sync(Tracker.LogAsync(sport.Id, at: Friday.ToDateTime(new TimeOnly(18, 0))));
        var cut = RenderCalendar("day=2026-11-13");

        cut.Find("[data-testid=day-panel-activity]").Click();

        Assert.NotNull(cut.Find("[data-testid=entry-editor]"));
    }

    [Fact]
    public void A_tap_on_a_planned_check_logs_it_on_that_day()
    {
        var daily = Add(Check("Read", Frequency.Daily));
        var cut = RenderCalendar("day=2026-11-13");

        cut.Find("[data-testid=day-panel-planned]").Click();

        var entry = Assert.Single(Tracker.EntriesFor(daily.Id));
        Assert.Equal(Friday, entry.Date);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=day-panel-planned]")));
        Assert.Single(cut.FindAll("[data-testid=day-panel-activity]"));
    }

    [Fact]
    public void Plus_shows_the_activities_to_log_on_that_day()
    {
        Add(Check("Sport"));
        AddTemplate("mood");
        var cut = RenderCalendar("day=2026-11-13");

        cut.Find("[data-testid=day-panel-add]").Click();

        var tiles = cut.FindAll("[data-testid=qa-tile]");
        Assert.Single(tiles); // activities only, not the mood tracker
        tiles[0].Click();
        Assert.Equal(Friday, Assert.Single(Tracker.Entries).Date);
    }

    [Fact]
    public void A_tracker_row_steps_on_the_panel_day()
    {
        var water = AddTemplate("water");
        var cut = RenderCalendar("day=2026-11-13");

        cut.Find("[data-testid=day-panel-tracker-plus]").Click();

        Assert.Equal(Friday, Assert.Single(Tracker.EntriesFor(water.Id)).Date);
        cut.WaitForAssertion(() => Assert.Equal("1/8", cut.Find("[data-testid=day-panel-tracker-value]").TextContent));
        Assert.True(Tracker.TrackerValueOn(water, Today).IsEmpty);
    }

    [Fact]
    public void A_tracker_row_shows_only_its_value_out_of_its_retroactive_days_or_in_the_future()
    {
        var water = AddTemplate("water");
        water.EditableDays = 1;
        Sync(Tracker.SaveActivityAsync(water));
        Sync(Tracker.LogAsync(water.Id, 2, at: Friday.ToDateTime(new TimeOnly(8, 0))));

        var cut = RenderCalendar("day=2026-11-13");
        Assert.Empty(cut.FindAll("[data-testid=day-panel-tracker] button"));
        Assert.Equal("2/8", cut.Find("[data-testid=day-panel-tracker-value]").TextContent);

        cut = RenderCalendar("day=2026-11-17");
        Assert.Empty(cut.FindAll("[data-testid=day-panel-tracker] button"));

        cut = RenderCalendar("day=2026-11-15");
        Assert.NotEmpty(cut.FindAll("[data-testid=day-panel-tracker-plus]"));
    }

    [Fact]
    public void A_scale_row_moves_through_the_levels()
    {
        var mood = AddTemplate("mood");
        var cut = RenderCalendar("day=2026-11-13");

        cut.Find("[data-testid=day-panel-tracker-right]").Click();
        cut.Find("[data-testid=day-panel-tracker-right]").Click();

        Assert.Equal(mood.Options[1].Id, Tracker.TrackerValueOn(mood, Friday).Level?.Id);
    }

    [Fact]
    public void The_note_is_saved_and_marks_the_day_in_the_month_and_the_week()
    {
        var cut = RenderCalendar("view=month&day=2026-11-13");

        var note = cut.Find("[data-testid=day-note]");
        note.Input("  Concert  ");
        note.Change("  Concert  ");

        Assert.Equal("Concert", Tracker.NoteOn(Friday));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=calendar-note]")));
        Assert.Contains("note", cut.Find("[data-date='2026-11-13']").GetAttribute("aria-label"));
        Assert.NotNull(cut.Find("[data-date='2026-11-13'] [data-testid=calendar-note]"));

        cut = RenderCalendar("view=week&date=2026-11-13");
        Assert.NotNull(cut.Find("[data-testid=week-day][data-date='2026-11-13'] [data-testid=calendar-note]"));
        Assert.Single(cut.FindAll("[data-testid=calendar-note]"));
    }

    [Fact]
    public void An_existing_note_shows_and_clearing_it_removes_it()
    {
        Sync(Tracker.SetNoteAsync(Friday, "Rain"));
        var cut = RenderCalendar("day=2026-11-13");

        var note = cut.Find("[data-testid=day-note]");
        Assert.Equal("Rain", note.GetAttribute("value"));
        note.Input("");
        cut.Find("[data-testid=day-panel-close]").Click(); // closing saves what was typed

        Assert.False(Tracker.HasNote(Friday));
    }

    [Fact]
    public void Closing_a_panel_opened_by_a_link_removes_the_day_from_the_address()
    {
        var cut = RenderCalendar("view=week&date=2026-11-16&day=2026-11-13");

        cut.Find("[data-testid=day-panel-close]").Click();

        Assert.DoesNotContain("day=", Nav.Uri);
        Assert.Contains("view=week", Nav.Uri);
    }

    [Fact]
    public void Closing_a_panel_opened_by_a_tap_goes_back_like_the_back_button()
    {
        var cut = RenderCalendar("view=month&date=2026-11-16");
        cut.Find("[data-date='2026-11-13']").ContextMenu(); // a long press
        Nav.NavigateTo(Nav.Uri); // the router would render the panel; bUnit renders again below
        cut.Render();

        cut.Find("[data-testid=day-panel-close]").Click();

        Assert.Contains(JSInterop.Invocations, i => i.Identifier == "history.back");
    }

    [Fact]
    public void A_tap_in_the_month_selects_the_day_for_the_summary_below_today_by_default()
    {
        var sport = Add(Check("Sport"));
        var mood = AddTemplate("mood");
        Sync(Tracker.LogAsync(sport.Id, at: Friday.ToDateTime(new TimeOnly(18, 0))));
        Sync(Tracker.LogAsync(mood.Id, optionId: mood.Options[0].Id, at: Friday.ToDateTime(new TimeOnly(19, 0))));
        Sync(Tracker.SetNoteAsync(Friday, "Concert"));
        var cut = RenderCalendar("view=month&date=2026-11-16");

        Assert.Equal("2026-11-16", cut.Find("[data-testid=cal-summary]").GetAttribute("data-date"));
        Assert.Contains("selected", cut.Find("[data-date='2026-11-16']").ClassName);
        Assert.Empty(cut.FindAll("[data-testid=cal-summary-note]"));

        var uri = Nav.Uri;
        cut.Find(".month-day[data-date='2026-11-13']").Click();

        Assert.Equal(uri, Nav.Uri); // a tap opens no panel
        Assert.Empty(cut.FindAll("[data-testid=day-panel]"));
        var summary = cut.Find("[data-testid=cal-summary]");
        Assert.Equal("2026-11-13", summary.GetAttribute("data-date"));
        Assert.Equal("true", cut.Find(".month-day[data-date='2026-11-13']").GetAttribute("aria-pressed"));
        Assert.DoesNotContain("selected", cut.Find(".month-day[data-date='2026-11-16']").ClassName);
        Assert.Contains("Sport", cut.Find("[data-testid=cal-summary-activity]").TextContent);
        Assert.Single(cut.FindAll("[data-testid=cal-summary-trackers] [data-testid=calendar-tracker]"));
        Assert.Contains("Concert", cut.Find("[data-testid=cal-summary-note]").TextContent);
        // Activities, then trackers, then the note.
        var order = summary.Children.Select(c => c.ClassName).ToList();
        Assert.Equal(["cal-summary-head", "ds-activities", "week-trackers", "ds-note"], order);
    }

    [Fact]
    public void The_summary_opens_the_full_day()
    {
        var cut = RenderCalendar("view=month&date=2026-11-16");

        cut.Find("[data-testid=cal-summary-open]").Click();

        Assert.Contains("day=2026-11-16", Nav.Uri);
    }

    [Fact]
    public void Another_month_selects_its_first_day()
    {
        var cut = RenderCalendar("view=month&date=2026-12-10");

        Assert.Equal("2026-12-01", cut.Find("[data-testid=cal-summary]").GetAttribute("data-date"));
    }

    [Fact]
    public void Escape_closes_the_panel()
    {
        var closed = false;
        var cut = Render<DayPanel>(p => p.Add(x => x.Date, Friday).Add(x => x.OnClose, () => closed = true));

        cut.Find("[data-testid=day-panel]").KeyDown("Escape");

        Assert.True(closed);
    }
}
