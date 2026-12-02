using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Track tab's week view (#99), its day editor (#114, #131) and the switch between views.</summary>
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
        var coffee = AddTracker(new Activity { Name = "Coffee", Kind = ActivityKind.Quantity, DailyLimit = 4, Color = "#6b4423" });
        var water = AddTracker(new Activity { Name = "Water", Kind = ActivityKind.Quantity, DailyGoal = 4, Color = "#0ea5e9" });
        var mood = AddTracker(ActivityTemplates.Create("mood", Today));
        Time.Advance(TimeSpan.FromDays(2)); // Wednesday
        var monday = Today;
        Log(vitamins, monday);
        Log(coffee, monday, 5);
        Log(coffee, monday.AddDays(1), 1);
        Log(water, monday, 2);
        Log(mood, monday, optionId: mood.Options[3].Id);

        var cut = Render<TrackerWeekView>();

        AngleSharp.Dom.IElement Row(Activity a) => cut.FindAll("[data-testid=tracker-week-row]").Single(r => r.TextContent.Contains(a.Name));
        string[] States(Activity a) => [.. Row(a).QuerySelectorAll("[data-testid=tracker-week-day]").Select(d => d.GetAttribute("data-state")!)];
        Assert.Equal(["Done", "Empty", "Empty", "Empty", "Empty", "Empty", "Empty"], States(vitamins));
        Assert.Equal(["LimitReached", "Progress", "Empty", "Empty", "Empty", "Empty", "Empty"], States(coffee));
        Assert.Equal(["Progress", "Empty", "Empty", "Empty", "Empty", "Empty", "Empty"], States(water));
        Assert.Equal(["Level", "Empty", "Empty", "Empty", "Empty", "Empty", "Empty"], States(mood)); // no default level

        var coffeeDays = Row(coffee).QuerySelectorAll("[data-testid=tracker-week-day]");
        Assert.Equal("✕", coffeeDays[0].TextContent.Trim()); // a small cross at the limit
        Assert.StartsWith("--c:#6b4423;--p:40%", coffeeDays[1].GetAttribute("style")); // 1 of 4: from a fifth
        Assert.Equal("Coffee, Mon 16 Nov: 5 of at most 4, limit reached", coffeeDays[0].GetAttribute("aria-label"));
        Assert.StartsWith("--c:#0ea5e9;--p:60%", Row(water).QuerySelector("[data-testid=tracker-week-day]")!.GetAttribute("style"));
        Assert.Contains($"--c:{mood.Options[3].Color};--p:100%", Row(mood).QuerySelector("[data-testid=tracker-week-day]")!.GetAttribute("style"));
        Assert.Contains("--p:0%", Row(mood).QuerySelectorAll("[data-testid=tracker-week-day]")[1].GetAttribute("style"));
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
        Assert.Equal("Water, Mon 16 Nov: 2 of 2, reached", day.GetAttribute("aria-label"));
    }

    private static AngleSharp.Dom.IElement Square(IRenderedComponent<TrackerWeekView> cut, DateOnly date) =>
        cut.Find($"[data-testid=tracker-week-day][data-date='{date:yyyy-MM-dd}']");

    [Fact]
    public void A_tap_on_a_past_square_edits_that_day_of_a_quantity()
    {
        var water = AddTracker(new Activity { Name = "Water", Kind = ActivityKind.Quantity, DailyGoal = 4, DefaultValue = 1 });
        Time.Advance(TimeSpan.FromDays(2)); // Wednesday
        var monday = Today;
        var cut = Render<TrackerWeekView>();
        Assert.Empty(cut.FindAll("[data-testid=tracker-day-editor]"));

        Square(cut, monday).Click();

        var editor = cut.Find("[data-testid=tracker-day-editor]");
        Assert.Equal("2026-11-16", editor.GetAttribute("data-date"));
        Assert.Equal("Mon 16 Nov", cut.Find("#tracker-day-title").TextContent);
        cut.Find("[data-testid=tracker-day-plus]").Click();
        cut.Find("[data-testid=tracker-day-plus]").Click();
        Assert.Equal("Water: 2 of 4", cut.Find("[data-testid=tracker-day-value]").GetAttribute("aria-label"));
        Assert.Equal(2, Tracker.TrackerValueOn(water, monday).Total);
        Assert.Equal(0, Tracker.TrackerValueOn(water, Tracker.Today).Total); // not today
        Assert.Equal("Progress", Square(cut, monday).GetAttribute("data-state"));

        cut.Find("[data-testid=tracker-day-minus]").Click();
        Assert.Equal(1, Tracker.TrackerValueOn(water, monday).Total);

        cut.Find("[data-testid=tracker-day-close]").Click();
        Assert.Empty(cut.FindAll("[data-testid=tracker-day-editor]"));
    }

    [Fact]
    public void The_editor_toggles_a_check_and_picks_or_clears_a_level()
    {
        var vitamins = AddTracker(Check("Vitamins"));
        var mood = AddTracker(ActivityTemplates.Create("mood", Today.AddDays(-30)));
        Time.Advance(TimeSpan.FromDays(1)); // Tuesday
        var monday = Today;
        var cut = Render<TrackerWeekView>();

        AngleSharp.Dom.IElement Day(Activity a) => cut.FindAll("[data-testid=tracker-week-row]").Single(r => r.TextContent.Contains(a.Name))
            .QuerySelector($"[data-date='{monday:yyyy-MM-dd}']")!;

        Day(vitamins).Click();
        cut.Find("[data-testid=tracker-day-check]").Click();
        Assert.Equal("Done", Day(vitamins).GetAttribute("data-state"));
        Assert.Equal("true", cut.Find("[data-testid=tracker-day-check]").GetAttribute("aria-pressed"));
        cut.Find("[data-testid=tracker-day-check]").Click();
        Assert.Equal("Empty", Day(vitamins).GetAttribute("data-state"));
        cut.Find("[data-testid=tracker-day-editor]").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Empty(cut.FindAll("[data-testid=tracker-day-editor]"));

        Day(mood).Click();
        var levels = cut.FindAll("[data-testid=tracker-day-level]");
        Assert.Equal(mood.Options.Count, levels.Count);
        Assert.True(cut.Find("[data-testid=tracker-day-clear]").HasAttribute("disabled"));
        levels[3].Click();
        Assert.Equal(mood.Options[3].Id, Tracker.TrackerValueOn(mood, monday).Level!.Id);
        Assert.Equal("true", cut.FindAll("[data-testid=tracker-day-level]")[3].GetAttribute("aria-pressed"));
        Assert.Equal("Level", Day(mood).GetAttribute("data-state"));
        cut.FindAll("[data-testid=tracker-day-level]")[1].Click();
        Assert.Equal(mood.Options[1].Id, Tracker.TrackerValueOn(mood, monday).Level!.Id);
        Assert.Single(Tracker.EntriesOn(monday, mood.Id));

        cut.Find("[data-testid=tracker-day-clear]").Click();
        Assert.True(Tracker.TrackerValueOn(mood, monday).IsEmpty);
        Assert.Equal("Empty", Day(mood).GetAttribute("data-state"));
    }

    [Fact]
    public void Days_to_come_and_beyond_the_retroactive_days_cannot_be_tapped()
    {
        var vitamins = AddTracker(Check("Vitamins"));
        vitamins.EditableDays = 2;
        Sync(Tracker.SaveActivityAsync(vitamins));
        var cut = Render<TrackerWeekView>();

        // Monday: today is editable, the rest of the week is to come.
        var days = cut.FindAll("[data-testid=tracker-week-day]");
        Assert.Equal(["button", "span", "span", "span", "span", "span", "span"], days.Select(d => d.TagName.ToLowerInvariant()));

        // Last week: Sunday and Saturday, two days back, only.
        cut.Find("[data-testid=tracker-week-prev]").Click();
        days = cut.FindAll("[data-testid=tracker-week-day]");
        Assert.Equal(["span", "span", "span", "span", "span", "button", "button"], days.Select(d => d.TagName.ToLowerInvariant()));
        Assert.Throws<MissingEventHandlerException>(() => days[4].Click()); // nothing to tap
        Assert.Empty(cut.FindAll("[data-testid=tracker-day-editor]"));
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
