using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

public class CalendarPageTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void Month_view_shows_full_weeks_and_entries_on_their_day()
    {
        var sport = Add(Check("Sport"));
        Sync(Tracker.LogAsync(sport.Id, at: new DateTime(2026, 11, 5, 18, 0, 0)));

        var cut = Render<CalendarPage>();

        Assert.Equal("November 2026", cut.Find("[data-testid=calendar-title]").TextContent);
        Assert.Equal(42, cut.FindAll(".month-day").Count);
        Assert.Equal("Mon", cut.FindAll(".month-dow")[0].TextContent);
        Assert.Single(cut.Find("[data-date='2026-11-05']").QuerySelectorAll(".badge"));
        Assert.Empty(cut.Find("[data-date='2026-11-06']").QuerySelectorAll(".badge"));
        Assert.Contains("today", cut.Find("[data-date='2026-11-16']").ClassName);
    }

    [Fact]
    public void Planned_but_not_done_activities_are_shown_faded()
    {
        Add(Check("Daily", Frequency.Daily));
        var cut = Render<CalendarPage>();
        Assert.Single(cut.Find("[data-date='2026-11-16']").QuerySelectorAll(".badge.faded"));
    }

    [Fact]
    public void First_day_of_week_setting_is_respected()
    {
        Sync(Tracker.SetFirstDayOfWeekAsync(DayOfWeek.Sunday));
        var cut = Render<CalendarPage>();
        Assert.Equal("Sun", cut.FindAll(".month-dow")[0].TextContent);
    }

    [Fact]
    public void Next_button_moves_one_month()
    {
        var cut = Render<CalendarPage>();
        cut.Find("[aria-label=Next]").Click();
        Assert.Contains("view=month", Nav.Uri);
        Assert.Contains("date=2026-12-16", Nav.Uri);
    }

    [Fact]
    public void A_long_press_on_a_day_opens_its_day_panel()
    {
        var cut = Render<CalendarPage>();
        cut.Find("[data-date='2026-11-03']").ContextMenu();
        Assert.Contains("day=2026-11-03", Nav.Uri);
        Assert.DoesNotContain("view=day", Nav.Uri);
    }

    [Fact]
    public void Week_view_lists_entries_per_day()
    {
        var music = AddTemplate("music");
        Sync(Tracker.LogAsync(music.Id, 25, at: new DateTime(2026, 11, 18, 20, 0, 0)));

        Nav.NavigateTo("calendar?view=week&date=2026-11-18");
        var cut = Render<CalendarPage>();

        Assert.Equal("16 – 22 Nov 2026", cut.Find("[data-testid=calendar-title]").TextContent);
        var columns = cut.FindAll(".week-col");
        Assert.Equal(7, columns.Count);
        Assert.Contains("25 min", columns[2].TextContent);
    }

    [Fact]
    public void Week_view_filters_by_activity()
    {
        var a = Add(Check("Sport"));
        var b = Add(Check("Chess"));
        Sync(Tracker.LogAsync(a.Id));
        Sync(Tracker.LogAsync(b.Id));

        Nav.NavigateTo($"calendar?view=week&activity={a.Id}");
        var cut = Render<CalendarPage>();

        var monday = cut.Find("[data-testid=week-day][data-date='2026-11-16']");
        Assert.Contains("Sport", monday.TextContent);
        Assert.DoesNotContain("Chess", monday.TextContent);
    }
}

public class HeatmapTests : WebTestBase
{
    [Fact]
    public void Panel_shows_the_levels_of_an_activity_under_its_name()
    {
        var music = AddTemplate("music");
        Sync(Tracker.LogAsync(music.Id, 60, at: Today.ToDateTime(new TimeOnly(8, 0))));
        Sync(Tracker.LogAsync(music.Id, 15, at: Today.AddDays(-1).ToDateTime(new TimeOnly(8, 0))));

        var cut = Render<HeatmapPanel>(p => p
            .Add(x => x.Activity, music)
            .Add(x => x.From, Today.AddDays(-6))
            .Add(x => x.To, Today));

        Assert.Equal(music.Name, cut.Find(".heatmap-title .heatmap-name").TextContent);
        Assert.Empty(cut.FindAll(".stat")); // the numbers are in the Stats list (#125)
        var cells = cut.FindAll(".hm-cell[data-level]");
        Assert.Equal(7, cells.Count);
        Assert.Equal("2", cells[^1].GetAttribute("data-level")); // two steps of its 30 min (#126)
        Assert.Equal("1", cells[^2].GetAttribute("data-level"));
        Assert.Contains("60 min", cells[^1].GetAttribute("title"));
        Assert.Empty(cut.FindAll(".heatmap-legend"));
    }

    [Fact]
    public void Mood_cells_use_option_color()
    {
        var mood = AddTemplate("mood");
        Sync(Tracker.LogAsync(mood.Id, optionId: "awful"));

        var cut = Render<HeatmapPanel>(p => p.Add(x => x.Activity, mood).Add(x => x.From, Today).Add(x => x.To, Today));

        Assert.Contains("--c:#3b82f6", cut.Find(".hm-cell[data-level]").GetAttribute("style"));
    }

    [Fact]
    public void Clicking_a_cell_opens_that_day_in_calendar()
    {
        var sport = AddTemplate("sport");
        var cut = Render<HeatmapPanel>(p => p.Add(x => x.Activity, sport).Add(x => x.From, Today.AddDays(-2)).Add(x => x.To, Today));
        cut.FindAll(".hm-cell[data-level]")[0].Click();
        Assert.Contains($"calendar?view=month&date=2026-11-14&day=2026-11-14&activity={sport.Id}", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void The_heatmaps_are_a_list_with_one_per_active_activity()
    {
        AddTemplate("music");
        AddTemplate("mood");
        var sport = AddTemplate("sport");
        var old = AddTemplate("reading");
        Sync(Tracker.SetArchivedAsync(old.Id, true));

        Services.GetRequiredService<NavigationManager>().NavigateTo("activities?view=stats");
        var cut = Render<ActivitiesPage>();

        // The mood is a tracker: its heatmap is in Track (#100). No pickers, no settings icon (#125).
        Assert.Equal(["Music practice", sport.Name], cut.FindAll("[data-testid=heatmap-panel] .heatmap-name").Select(h => h.TextContent));
        Assert.Empty(cut.FindAll("[data-testid=activity-chip]"));
        Assert.Empty(cut.FindAll("[data-testid=heatmap-settings]"));
    }

    [Fact]
    public void The_calendar_has_no_heatmap_and_its_old_links_open_the_activities_heatmaps()
    {
        var sport = AddTemplate("sport");
        var nav = Services.GetRequiredService<NavigationManager>();

        Assert.Equal(["Week", "Month"], Render<CalendarPage>().FindAll(".segmented button").Select(b => b.TextContent.Trim()));

        // The heatmaps are in the Activities tab (#119, #125), with their period and grid; the other options are dropped.
        nav.NavigateTo($"calendar?view=heatmap&date=2026-11-02&activity={sport.Id}&range=2025&grid=hours");
        Render<CalendarPage>();
        Assert.Equal(nav.BaseUri + "activities?view=stats&range=2025&grid=hours", nav.Uri);

        var cut = Render<ActivitiesPage>();
        Assert.Single(cut.FindAll("[data-testid=week-hour-panel]"));
        Assert.Equal("2025", cut.Find("[data-testid=heatmap-range]").GetAttribute("value"));
    }

    [Fact]
    public void Old_heatmap_links_open_the_activities_heatmaps()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("heatmap?separate=1&activity=all");

        Render<HeatmapPage>();

        Assert.Equal(nav.BaseUri + "activities?view=stats", nav.Uri);
    }
}
