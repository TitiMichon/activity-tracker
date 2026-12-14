using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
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
    public void A_quantity_is_as_strong_as_its_amount_full_at_its_goal_without_a_legend()
    {
        var water = Water();
        water.DailyGoal = 8;
        Sync(Tracker.SaveActivityAsync(water));
        Log(water, Today.AddDays(-1), 2);
        Log(water, Today, 10);

        var cut = Render<TrackerStatsView>();

        var days = cut.FindAll("[data-testid=tracker-stats-month] .hm-cell:not(.out)");
        Assert.Contains("pct", days[14].ClassName);
        Assert.Equal("--c:#0ea5e9;--p:25%", days[14].GetAttribute("style"));
        Assert.Equal("--c:#0ea5e9;--p:100%", days[15].GetAttribute("style")); // over the goal: full
        Assert.DoesNotContain("pct", days[13].ClassName); // nothing logged

        cut.Find("[data-testid=tracker-stats-mode-year]").Click();
        Assert.Contains("--p:25%", cut.FindAll(".heatmap-cells .hm-cell.pct")[0].GetAttribute("style"));
        Assert.Empty(cut.FindAll(".heatmap-legend"));
    }

    [Fact]
    public void A_check_has_two_states()
    {
        var vitamins = AddTracker(Check("Vitamins"));
        Log(vitamins, Today);
        Log(vitamins, Today);

        var cut = Render<TrackerStatsView>();

        var days = cut.FindAll("[data-testid=tracker-stats-month] .hm-cell:not(.out)");
        Assert.Equal("4", days[15].GetAttribute("data-level"));
        Assert.Equal("0", days[14].GetAttribute("data-level"));
        Assert.Empty(cut.FindAll("[data-testid=tracker-stats-month] .hm-cell.pct"));
    }

    [Fact]
    public void The_stats_follow_the_month_or_the_year_shown()
    {
        var water = Water();
        Log(water, Today, 3);
        Log(water, Today.AddDays(-10), 2);
        Log(water, new DateOnly(2026, 10, 20), 4);
        Log(water, new DateOnly(2025, 12, 31), 1);
        var vitamins = AddTracker(Check("Vitamins"));
        Log(vitamins, Today);
        Log(vitamins, Today.AddDays(-1));

        var cut = Render<TrackerStatsView>();
        string Stat(string id) => cut.Find($"[data-testid=tracker-stats-{id}] .stat-value").TextContent;

        // November: up to today, the 16th.
        Assert.Equal("5", Stat("total"));
        Assert.Contains("glasses", cut.Find("[data-testid=tracker-stats-total]").TextContent);
        Assert.Equal("0.3", Stat("per-day")); // 5 over 16 days
        Assert.Empty(cut.FindAll("[data-testid=tracker-stats-week]"));

        cut.Find("[data-testid=tracker-stats-prev]").Click(); // October
        Assert.Equal("4", Stat("total"));
        cut.Find("[data-testid=tracker-stats-mode-year]").Click(); // 2026
        Assert.Equal("9", Stat("total"));
        cut.Find("[data-testid=tracker-stats-prev]").Click(); // 2025: logged before the start
        Assert.Equal("1", Stat("total"));

        cut.FindAll("[data-testid=tracker-stats-pick]").Single(b => b.GetAttribute("aria-label") == "Vitamins").Click();
        Assert.Equal("0/0", Stat("done")); // 2025: before the tracker
        cut.Find("[data-testid=tracker-stats-mode-month]").Click(); // back to this month
        Assert.Equal("2/16", Stat("done"));
        Assert.Equal("13%", Stat("rate"));
    }

    [Fact]
    public void The_stats_are_in_their_own_card_under_the_heatmap()
    {
        Water();
        var cut = Render<TrackerStatsView>();

        var cards = cut.FindAll("section.card");
        Assert.Equal(["tracker-stats", "tracker-stats-summary"], cards.Select(c => c.GetAttribute("data-testid")));
        Assert.Empty(cards[0].QuerySelectorAll(".ts-stat"));
        Assert.Equal(2, cards[1].QuerySelectorAll(".ts-stat").Length);
    }

    [Fact]
    public void A_scale_has_a_podium_of_its_most_common_levels_of_the_period_shown()
    {
        var mood = AddTracker(ActivityTemplates.Create("mood", Today.AddDays(-30)));
        mood.Options[4].Label = "Great";
        mood.Options[4].Icon = "😄";
        mood.Options[1].Label = ""; // names come back with #110
        Sync(Tracker.SaveActivityAsync(mood));
        Log(mood, Today, optionId: mood.Options[4].Id);
        Log(mood, Today.AddDays(-1), optionId: mood.Options[4].Id); // Sunday: last week
        Log(mood, Today.AddDays(-2), optionId: mood.Options[1].Id);
        Log(mood, Today.AddDays(-3), optionId: mood.Options[1].Id);
        Log(mood, Today.AddDays(-4), optionId: mood.Options[1].Id);
        Log(mood, Today.AddDays(-5), optionId: mood.Options[0].Id);
        Log(mood, Today.AddDays(-6), optionId: mood.Options[3].Id);

        var cut = Render<TrackerStatsView>();

        // The month shown: three places, in their level's color with a count that reads on it.
        Assert.Empty(cut.FindAll("[data-testid=tracker-podium-month]")); // no period of its own
        var places = cut.FindAll("[data-testid=tracker-podium-place]");
        Assert.Equal(["1", "2", "3"], places.Select(p => p.GetAttribute("data-place")));
        Assert.Equal(["3", "2", "1"], places.Select(p => p.QuerySelector(".ts-bar")!.TextContent));
        var bar = places[1].QuerySelector(".ts-bar")!.GetAttribute("style");
        Assert.Contains($"--c:{mood.Options[4].Color}", bar);
        Assert.Contains($"--ct:{EntryAppearance.ContrastText(mood.Options[4].Color)}", bar);
        Assert.Equal("😄", places[1].QuerySelector(".ts-place-icon")!.TextContent); // the emoji and the name above
        Assert.Equal("Great", places[1].QuerySelector(".ts-place-name")!.TextContent);
        Assert.Equal("2nd: 😄 Great, 2 days", places[1].GetAttribute("aria-label"));
        Assert.Empty(places[0].QuerySelectorAll(".ts-place-name")); // no name: the emoji alone, if any
        Assert.Equal("1st: level 2, 3 days", places[0].GetAttribute("aria-label"));

        // October: nothing; the year: the same three places.
        cut.Find("[data-testid=tracker-stats-prev]").Click();
        Assert.NotNull(cut.Find("[data-testid=tracker-podium-empty]"));
        cut.Find("[data-testid=tracker-stats-mode-year]").Click();
        Assert.Equal(["3", "2", "1"], cut.FindAll("[data-testid=tracker-podium-place] .ts-bar").Select(b => b.TextContent));
    }

    [Fact]
    public void A_scale_with_nothing_logged_has_an_empty_podium()
    {
        AddTracker(ActivityTemplates.Create("mood", Today.AddDays(-30)));

        var cut = Render<TrackerStatsView>();

        Assert.NotNull(cut.Find("[data-testid=tracker-podium-empty]"));
        Assert.Empty(cut.FindAll("[data-testid=tracker-podium-place]"));
    }

    [Fact]
    public void The_switch_offers_the_month_or_the_year_only()
    {
        var water = Water();
        Log(water, Today, 7);
        var cut = Render<TrackerStatsView>();
        Assert.Contains("active", cut.Find("[data-testid=tracker-stats-mode-month]").ClassList);
        Assert.Equal(["month", "year"], cut.FindAll(".ts-modes button").Select(b => b.GetAttribute("data-testid")!["tracker-stats-mode-".Length..]));
        Assert.Empty(cut.FindAll("[data-testid=tracker-stats-weeks]"));

        cut.Find("[data-testid=tracker-stats-mode-year]").Click();
        Assert.Equal("2026", cut.Find("[data-testid=tracker-stats-period]").TextContent);
        Assert.Equal(365, cut.FindAll("[data-testid=heatmap] .heatmap-cells .hm-cell:not(.out)").Count);
        cut.Find("[data-testid=tracker-stats-prev]").Click();
        Assert.Equal("2025", cut.Find("[data-testid=tracker-stats-period]").TextContent);
    }

    [Fact]
    public void A_tap_on_a_day_of_the_month_edits_it_within_the_retroactive_days()
    {
        var water = Water();
        water.EditableDays = 3;
        Sync(Tracker.SaveActivityAsync(water));
        var cut = Render<TrackerStatsView>();
        AngleSharp.Dom.IElement Cell(DateOnly d) => cut.Find($"[data-testid=tracker-stats-month] [data-date='{d:yyyy-MM-dd}']");

        // Today and three days back can be tapped; earlier days and days to come cannot.
        Assert.Equal("button", Cell(Today.AddDays(-3)).TagName.ToLowerInvariant());
        Assert.Equal("span", Cell(Today.AddDays(-4)).TagName.ToLowerInvariant());
        Assert.Equal("span", Cell(Today.AddDays(1)).TagName.ToLowerInvariant());
        Assert.Throws<MissingEventHandlerException>(() => Cell(Today.AddDays(-4)).Click());
        Assert.Empty(cut.FindAll("[data-testid=tracker-day-editor]"));

        Cell(Today.AddDays(-2)).Click();
        Assert.Equal("2026-11-14", cut.Find("[data-testid=tracker-day-editor]").GetAttribute("data-date"));
        cut.Find("[data-testid=tracker-day-plus]").Click();
        Assert.Equal(1, Tracker.TrackerValueOn(water, Today.AddDays(-2)).Total);
        Assert.Equal("Sat 14 Nov: 1 glasses", Cell(Today.AddDays(-2)).GetAttribute("aria-label"));
        Assert.Equal("1", cut.Find("[data-testid=tracker-stats-total] .stat-value").TextContent); // the stats follow
    }

    [Fact]
    public void A_tap_on_a_day_of_the_year_edits_it_only_when_it_can_still_be_changed()
    {
        var vitamins = AddTracker(Check("Vitamins"));
        var cut = Render<TrackerStatsView>();
        cut.Find("[data-testid=tracker-stats-mode-year]").Click();
        AngleSharp.Dom.IElement Cell(string day) =>
            cut.FindAll("[data-testid=heatmap] .heatmap-cells .hm-cell:not(.out)").Single(c => c.GetAttribute("aria-label")!.StartsWith(day));

        Cell("Sun 1 Mar 2026").Click(); // too far back
        Assert.Empty(cut.FindAll("[data-testid=tracker-day-editor]"));
        Cell("Tue 17 Nov 2026").Click(); // to come
        Assert.Empty(cut.FindAll("[data-testid=tracker-day-editor]"));

        Cell("Sun 15 Nov 2026").Click();
        cut.Find("[data-testid=tracker-day-check]").Click();
        Assert.False(Tracker.TrackerValueOn(vitamins, Today.AddDays(-1)).IsEmpty);
        Assert.Equal("1/31", cut.Find("[data-testid=tracker-stats-done] .stat-value").TextContent);
    }

    [Fact]
    public void The_activities_stats_show_the_trackers_stats()
    {
        Water();
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("activities?view=stats&show=trackers");

        var cut = Render<ActivitiesPage>();

        Assert.NotNull(cut.Find("[data-testid=tracker-stats]"));
        Assert.Equal("true", cut.Find("[data-testid=insights-trackers]").GetAttribute("aria-pressed"));
    }

    [Theory]
    [InlineData("track?view=stats", "activities?view=stats&show=trackers")]
    [InlineData("track?view=blocks", "activities?view=trackers")]
    [InlineData("track", "activities?view=trackers")]
    public void Old_track_links_lead_to_the_activities_tab(string link, string target)
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo(link);

        Render<TrackPage>();

        Assert.Equal(nav.BaseUri + target, nav.Uri);
    }

    [Fact]
    public void The_heatmap_view_is_for_activities_only()
    {
        var water = Water();
        var sport = Add(Check("Sport"));
        Log(water, Today, 3);
        Log(sport, Today);

        foreach (var show in new[] { "heatmap", "stats", "objectives" })
        {
            var cut = Render<ActivityInsights>(p => p.Add(x => x.ShowParam, show));
            Assert.DoesNotContain("Water", cut.Markup);
        }

        Assert.Equal(["Sport"], Render<ActivityInsights>().FindAll("[data-testid=heatmap-panel] .heatmap-name").Select(h => h.TextContent));
    }
}
