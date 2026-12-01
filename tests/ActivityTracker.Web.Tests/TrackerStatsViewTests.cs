using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Track tab's heatmap and stats (#100), and trackers leaving the Heatmap view.</summary>
public class TrackerStatsViewTests : WebTestBase
{
    private Activity AddTracker(Activity activity)
    {
        activity.IsTracker = true;
        activity.StartDate = Today.AddDays(-30);
        return Add(activity);
    }

    private void Log(Activity a, DateOnly date, double? value = null, string? optionId = null) =>
        Sync(Tracker.LogAsync(a.Id, value, optionId, date.ToDateTime(new TimeOnly(8, 0))));

    private Activity Water() => AddTracker(new Activity { Name = "Water", Icon = "💧", Color = "#0ea5e9", Kind = ActivityKind.Quantity, Unit = "glasses" });

    [Fact]
    public void Opens_on_the_first_tracker_with_the_days_of_the_month()
    {
        var water = Water();
        AddTracker(Check("Vitamins"));
        Log(water, Today, 3);

        var cut = Render<TrackerStatsView>();

        Assert.Equal(["Water", "Vitamins"], cut.FindAll("[data-testid=tracker-stats-pick]").Select(b => b.GetAttribute("aria-label")));
        Assert.Equal("true", cut.FindAll("[data-testid=tracker-stats-pick]")[0].GetAttribute("aria-pressed"));
        Assert.Equal("November 2026", cut.Find("[data-testid=tracker-stats-period]").TextContent);
        var days = cut.FindAll("[data-testid=tracker-stats-month] .hm-cell:not(.out)");
        Assert.Equal(30, days.Count);
        Assert.Equal("Mon 16 Nov: 3 glasses", days[15].GetAttribute("aria-label"));
        Assert.Equal("4", days[15].GetAttribute("data-level"));
        Assert.True(cut.Find("[data-testid=tracker-stats-next]").HasAttribute("disabled"));
    }

    [Fact]
    public void Stats_per_week_month_and_lifetime_follow_the_kind()
    {
        var water = Water();
        Log(water, Today, 3);
        Log(water, Today.AddDays(-10), 2);
        var vitamins = AddTracker(Check("Vitamins"));
        Log(vitamins, Today);
        var mood = AddTracker(ActivityTemplates.Create("mood", Today.AddDays(-30)));
        Log(mood, Today, optionId: mood.Options[4].Id);

        var cut = Render<TrackerStatsView>();
        Assert.Equal("3", cut.Find("[data-testid=tracker-stats-week] .stat-value").TextContent);
        Assert.Equal("5", cut.Find("[data-testid=tracker-stats-month] .stat-value").TextContent);
        Assert.Contains("glasses", cut.Find("[data-testid=tracker-stats-lifetime]").TextContent);

        cut.FindAll("[data-testid=tracker-stats-pick]").Single(b => b.GetAttribute("aria-label") == "Vitamins").Click();
        Assert.Equal("1/1", cut.Find("[data-testid=tracker-stats-week] .stat-value").TextContent); // Monday: one day so far
        Assert.Equal("1/31", cut.Find("[data-testid=tracker-stats-lifetime] .stat-value").TextContent);

        cut.FindAll("[data-testid=tracker-stats-pick]").Single(b => b.GetAttribute("aria-label") == "Mood").Click();
        Assert.NotNull(cut.Find("[data-testid=tracker-stats-week] .ts-dot"));
        Assert.Contains(mood.Options[4].Color, cut.Find("[data-testid=tracker-stats-week] .ts-dot").GetAttribute("style"));
    }

    [Fact]
    public void The_settings_switch_to_the_weeks_or_the_days_of_the_year()
    {
        var water = Water();
        Log(water, Today, 7);
        var cut = Render<TrackerStatsView>();
        Assert.Empty(cut.FindAll("[data-testid=tracker-stats-mode-year]"));

        cut.Find("[data-testid=tracker-stats-settings]").Click();
        cut.Find("[data-testid=tracker-stats-mode-weeks]").Click();
        Assert.Equal("2026", cut.Find("[data-testid=tracker-stats-period]").TextContent);
        Assert.Equal(52, cut.FindAll("[data-testid=tracker-stats-weeks] .hm-cell").Count);
        Assert.Contains("Week of 16 Nov: 7 glasses a day on average", cut.Markup);

        cut.Find("[data-testid=tracker-stats-mode-year]").Click();
        Assert.Equal(365, cut.FindAll("[data-testid=heatmap] .heatmap-cells .hm-cell:not(.out)").Count);
        cut.Find("[data-testid=tracker-stats-prev]").Click();
        Assert.Equal("2025", cut.Find("[data-testid=tracker-stats-period]").TextContent);
    }

    [Fact]
    public void The_track_tab_shows_the_stats()
    {
        Water();
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("track?view=stats");

        var cut = Render<TrackPage>();

        Assert.NotNull(cut.Find("[data-testid=tracker-stats]"));
        Assert.Equal("true", cut.Find("[data-testid=track-view-stats]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void The_heatmap_view_is_for_activities_only()
    {
        var water = Water();
        var sport = Add(Check("Sport"));
        Log(water, Today, 3);
        Log(sport, Today);

        var cut = Render<HeatmapView>();

        Assert.DoesNotContain(cut.FindAll(".chip"), c => c.TextContent.Contains("Water"));
        Assert.Contains(cut.FindAll(".chip"), c => c.TextContent.Contains("Sport"));
        Assert.Equal("1", cut.Find("[data-testid=stat-active-days]").TextContent);
        Assert.Equal("1", cut.FindAll(".stat-value")[1].TextContent); // one entry: Sport's

        var separate = Render<HeatmapView>(p => p.Add(x => x.SeparateParam, "1"));
        Assert.Equal(["Sport"], separate.FindAll("[data-testid=heatmap-panel] h2").Select(h => h.TextContent));

        var old = Render<HeatmapView>(p => p.Add(x => x.ActivityParam, water.Id.ToString()));
        Assert.Equal("All activities", old.Find("[data-testid=heatmap-panel] h2").TextContent);
    }
}
