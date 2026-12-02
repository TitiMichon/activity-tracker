using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Track tab's week view (#99) and the switch between views.</summary>
public class TrackerWeekViewTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private Activity AddTracker(Activity activity)
    {
        activity.IsTracker = true;
        activity.StartDate = Today.AddDays(-30);
        return Add(activity);
    }

    private void Log(Activity a, DateOnly date, double? value = null, string? optionId = null) =>
        Sync(Tracker.LogAsync(a.Id, value, optionId, date.ToDateTime(new TimeOnly(8, 0))));

    [Fact]
    public void Every_active_tracker_has_a_row_of_seven_days()
    {
        AddTracker(Check("Vitamins"));
        AddTracker(ActivityTemplates.Create("mood", Today));
        var old = AddTracker(Check("Old"));
        Sync(Tracker.SetTrackerActiveAsync(old.Id, false));
        Add(Check("Sport")); // an activity

        var cut = Render<TrackerWeekView>();

        var rows = cut.FindAll("[data-testid=tracker-week-row]");
        Assert.Equal(["Vitamins", "Mood"], rows.Select(r => r.QuerySelector(".tw-label")!.TextContent));
        Assert.All(rows, r => Assert.Equal(7, r.QuerySelectorAll("[data-testid=tracker-week-day]").Length));
        Assert.Equal("16 – 22 Nov", cut.Find("[data-testid=tracker-week-range]").TextContent);
    }

    [Fact]
    public void The_squares_follow_the_kind_of_tracker()
    {
        var vitamins = AddTracker(Check("Vitamins"));
        var coffee = AddTracker(new Activity { Name = "Coffee", Kind = ActivityKind.Quantity, DailyLimit = 1 });
        var water = AddTracker(new Activity { Name = "Water", Kind = ActivityKind.Quantity, DailyGoal = 4, Color = "#0ea5e9" });
        var mood = AddTracker(ActivityTemplates.Create("mood", Today));
        Time.Advance(TimeSpan.FromDays(2)); // Wednesday
        var monday = Today;
        Log(vitamins, monday);
        Log(coffee, monday, 2);
        Log(coffee, monday.AddDays(1), 1);
        Log(water, monday, 2);
        Log(mood, monday, optionId: mood.Options[3].Id);

        var cut = Render<TrackerWeekView>();

        string[] States(Activity a) => [.. cut.FindAll("[data-testid=tracker-week-row]")
            .Single(r => r.TextContent.Contains(a.Name))
            .QuerySelectorAll("[data-testid=tracker-week-day]").Select(d => d.GetAttribute("data-state")!)];
        Assert.Equal(["Done", "Empty", "Empty", "Empty", "Empty", "Empty", "Empty"], States(vitamins));
        Assert.Equal(["OverLimit", "AtLimit", "UnderLimit", "Empty", "Empty", "Empty", "Empty"], States(coffee));
        Assert.Equal("Progress", States(water)[0]);
        Assert.Equal("Level", States(mood)[0]);

        var waterDay = cut.FindAll("[data-testid=tracker-week-row]").Single(r => r.TextContent.Contains("Water")).QuerySelector("[data-testid=tracker-week-day]")!;
        Assert.Equal("--c:#0ea5e9;--p:60%", waterDay.GetAttribute("style"));
        var moodDay = cut.FindAll("[data-testid=tracker-week-row]").Single(r => r.TextContent.Contains("Mood")).QuerySelector("[data-testid=tracker-week-day]")!;
        Assert.Contains(mood.Options[3].Color, moodDay.GetAttribute("style"));
    }

    [Fact]
    public void A_met_goal_shows_a_check()
    {
        var water = AddTracker(new Activity { Name = "Water", Kind = ActivityKind.Quantity, DailyGoal = 2 });
        Log(water, Today, 2);

        var cut = Render<TrackerWeekView>();

        var day = cut.FindAll("[data-testid=tracker-week-day]")[0];
        Assert.Equal("Met", day.GetAttribute("data-state"));
        Assert.Equal("✓", day.TextContent.Trim());
        Assert.Equal("Water, Mon 16 Nov: reached", day.GetAttribute("aria-label"));
    }

    [Fact]
    public void Moves_between_weeks_up_to_this_one()
    {
        var vitamins = AddTracker(Check("Vitamins"));
        Log(vitamins, Today.AddDays(-7));
        var cut = Render<TrackerWeekView>();
        Assert.True(cut.Find("[data-testid=tracker-week-next]").HasAttribute("disabled"));
        Assert.Equal("Empty", cut.Find("[data-testid=tracker-week-day]").GetAttribute("data-state"));

        cut.Find("[data-testid=tracker-week-prev]").Click();

        Assert.Equal("9 – 15 Nov", cut.Find("[data-testid=tracker-week-range]").TextContent);
        Assert.Equal("Done", cut.Find("[data-testid=tracker-week-day]").GetAttribute("data-state"));
        cut.Find("[data-testid=tracker-week-next]").Click();
        Assert.Equal("16 – 22 Nov", cut.Find("[data-testid=tracker-week-range]").TextContent);
    }

    [Fact]
    public void The_track_tab_opens_on_the_week_in_the_middle_of_the_switch()
    {
        AddTracker(Check("Vitamins"));
        Nav.NavigateTo("track");
        var cut = Render<TrackPage>();
        Assert.NotNull(cut.Find("[data-testid=tracker-week]"));
        Assert.Equal("true", cut.Find("[data-testid=track-view-week]").GetAttribute("aria-pressed"));
        Assert.Equal(["blocks", "week", "stats"], cut.FindAll(".track-views button").Select(b => b.GetAttribute("data-testid")!["track-view-".Length..]));

        cut.Find("[data-testid=track-view-blocks]").Click();
        Assert.Equal(Nav.BaseUri + "track?view=blocks", Nav.Uri);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tracker-blocks]")));
        Assert.Empty(cut.FindAll("[data-testid=tracker-week]"));

        cut.Find("[data-testid=track-view-week]").Click();
        Assert.Equal(Nav.BaseUri + "track", Nav.Uri);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tracker-week]")));
    }

    [Fact]
    public void A_swipe_moves_to_the_view_next_to_it_and_stops_at_the_ends()
    {
        AddTracker(Check("Vitamins"));
        Nav.NavigateTo("track");
        var cut = Render<TrackPage>();
        Assert.Single(JSInterop.Invocations, i => i.Identifier == "tracker.trackSwipe");

        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(1)); // finger to the left: the stats come from the right
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tracker-stats]")));
        Assert.Contains("from-right", cut.Find("[data-testid=track-view]").ClassName);
        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(1)); // nothing after the stats
        Assert.Equal(Nav.BaseUri + "track?view=stats", Nav.Uri);

        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(-1));
        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(-1));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tracker-blocks]")));
        Assert.Contains("from-left", cut.Find("[data-testid=track-view]").ClassName);
        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(-1)); // nothing before the blocks
        Assert.Equal(Nav.BaseUri + "track?view=blocks", Nav.Uri);
    }
}
