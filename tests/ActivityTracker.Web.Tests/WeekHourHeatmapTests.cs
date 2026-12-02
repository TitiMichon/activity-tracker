using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

public class WeekHourHeatmapTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void Panel_counts_entries_per_weekday_and_hour()
    {
        var sport = AddTemplate("sport");
        var tuesday = Today.AddDays(-6); // Tue 10 Nov
        Sync(Tracker.LogAsync(sport.Id, at: tuesday.ToDateTime(new TimeOnly(19, 10))));
        Sync(Tracker.LogAsync(sport.Id, at: tuesday.ToDateTime(new TimeOnly(19, 45))));
        Sync(Tracker.LogAsync(sport.Id, at: Today.ToDateTime(new TimeOnly(7, 30))));

        var cut = Render<WeekHourPanel>(p => p.Add(x => x.Activity, sport).Add(x => x.From, Today.AddDays(-30)).Add(x => x.To, Today));

        Assert.Equal(7 * 24, cut.FindAll(".wh-grid .hm-cell").Count);
        var slot = cut.Find(".hm-cell[data-day=Tuesday][data-hour='19']");
        Assert.Equal("4", slot.GetAttribute("data-level"));
        Assert.Equal("Tue 19:00–20:00: 2 entries", slot.GetAttribute("title"));
        Assert.Equal("2", cut.Find(".hm-cell[data-day=Monday][data-hour='7']").GetAttribute("data-level"));
        Assert.Equal("3", cut.Find("[data-testid=stat-timed-entries]").TextContent);
        Assert.Equal("Tue 19:00–20:00", cut.Find("[data-testid=stat-busiest-time]").TextContent);
        Assert.Equal("Tuesday", cut.Find("[data-testid=stat-busiest-day]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=untimed]"));
    }

    [Fact]
    public void Rows_start_on_the_first_day_of_week_setting()
    {
        Sync(Tracker.SetFirstDayOfWeekAsync(DayOfWeek.Sunday));

        var cut = Render<WeekHourPanel>(p => p.Add(x => x.From, Today.AddDays(-30)).Add(x => x.To, Today));

        var days = cut.FindAll(".wh-day").Select(d => d.TextContent).ToList();
        Assert.Equal(["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"], days);
    }

    [Fact]
    public void Entries_without_a_time_are_left_out_and_counted_apart()
    {
        var sport = AddTemplate("sport");
        Sync(Tracker.LogAsync(sport.Id, at: Today.ToDateTime(TimeOnly.MinValue)));

        var cut = Render<WeekHourPanel>(p => p.Add(x => x.From, Today.AddDays(-30)).Add(x => x.To, Today));

        Assert.Equal("0", cut.Find("[data-testid=stat-timed-entries]").TextContent);
        Assert.Contains("1 entry without a time", cut.Find("[data-testid=untimed]").TextContent);
        Assert.Empty(cut.FindAll(".wh-grid .hm-cell:not(.l0)"));
    }

    [Fact]
    public void Hours_toggle_switches_the_heatmap_to_the_weekday_hour_grid()
    {
        AddTemplate("sport");
        Nav.NavigateTo("activities?view=stats");
        var cut = Render<ActivitiesPage>();
        Assert.Single(cut.FindAll("[data-testid=heatmap-panel]"));
        Assert.Empty(cut.FindAll("[aria-label=Grid]")); // behind the settings icon (#119)

        cut.Find("[data-testid=heatmap-settings]").Click();
        cut.FindAll("[aria-label=Grid] button").Single(b => b.TextContent == "Hours").Click();

        Assert.Contains("grid=hours", Nav.Uri);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=week-hour-panel]")));
        Assert.Empty(cut.FindAll("[data-testid=heatmap-panel]"));
        Assert.Equal("true", cut.FindAll("[aria-label=Grid] button").Single(b => b.TextContent == "Hours").GetAttribute("aria-pressed"));

        cut.FindAll("[aria-label=Grid] button").Single(b => b.TextContent == "Days").Click();

        Assert.DoesNotContain("grid=", Nav.Uri);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=heatmap-panel]")));
    }

    [Fact]
    public void Hours_grid_follows_the_selected_activity_and_one_per_activity()
    {
        var music = AddTemplate("music");
        AddTemplate("sport");
        Sync(Tracker.LogAsync(music.Id, 20, at: Today.ToDateTime(new TimeOnly(21, 5))));

        Nav.NavigateTo($"activities?view=stats&grid=hours&activity={music.Id}");
        var cut = Render<ActivitiesPage>();
        Assert.Contains(music.Name, cut.Find("[data-testid=week-hour-panel] h2").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=stat-timed-entries]").TextContent);

        Nav.NavigateTo("activities?view=stats&grid=hours&separate=1");
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-testid=week-hour-panel]").Count));
        Assert.Empty(cut.FindAll("[data-testid=heatmap-panel]"));
    }
}
