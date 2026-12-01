using ActivityTracker.Core.Models;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Trackers on the calendar (#101): dots in the month, marks in the week, and the background tracker's tint.</summary>
public class CalendarTrackerViewTests : WebTestBase
{
    private static readonly DateTime Morning = Today.ToDateTime(new TimeOnly(8, 0));

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private Activity AddMood(bool background = false)
    {
        var mood = AddTemplate("mood");
        if (background)
        {
            mood.CalendarBackground = true;
            Sync(Tracker.SaveActivityAsync(mood));
        }

        return mood;
    }

    private Activity AddWater(bool hidden = false)
    {
        var water = AddTemplate("water"); // daily goal: 8 glasses
        if (hidden)
        {
            water.HideFromCalendar = true;
            Sync(Tracker.SaveActivityAsync(water));
        }

        return water;
    }

    [Fact]
    public void A_tracker_is_a_dot_in_the_month_not_a_badge_nor_planned()
    {
        var mood = AddMood();
        var great = mood.Options[^1];
        Sync(Tracker.LogAsync(mood.Id, optionId: great.Id, at: Morning));

        var cut = Render<CalendarPage>();

        var today = cut.Find("[data-date='2026-11-16']");
        Assert.Empty(today.QuerySelectorAll(".badge"));
        var dot = today.QuerySelector("[data-testid=calendar-tracker-dot]")!;
        Assert.Contains(great.Color, dot.GetAttribute("style"));
        Assert.Contains("Mood", today.GetAttribute("aria-label"));

        // Mood is measured every day, but a day without a value shows nothing (no faded "planned" badge).
        var yesterday = cut.Find("[data-date='2026-11-15']");
        Assert.Empty(yesterday.QuerySelectorAll(".badge"));
        Assert.Empty(yesterday.QuerySelectorAll(".cal-dot"));
    }

    [Fact]
    public void A_tracker_hidden_from_the_calendar_shows_only_when_picked_in_the_filter()
    {
        var water = AddWater(hidden: true);
        Sync(Tracker.LogAsync(water.Id, 1, at: Morning));

        var cut = Render<CalendarPage>();
        Assert.Empty(cut.Find("[data-date='2026-11-16']").QuerySelectorAll(".cal-dot"));

        Nav.NavigateTo($"calendar?activity={water.Id}");
        cut = Render<CalendarPage>();
        Assert.Single(cut.Find("[data-date='2026-11-16']").QuerySelectorAll(".cal-dot"));
    }

    [Fact]
    public void The_week_shows_one_short_mark_per_tracker_instead_of_every_entry()
    {
        var water = AddWater();
        for (var i = 0; i < 3; i++)
        {
            Sync(Tracker.LogAsync(water.Id, 1, at: Morning));
        }

        Nav.NavigateTo("calendar?view=week&date=2026-11-16");
        var cut = Render<CalendarPage>();

        var monday = cut.Find(".week-col[data-date='2026-11-16']");
        Assert.Empty(monday.QuerySelectorAll(".week-item"));
        var mark = monday.QuerySelector("[data-testid=calendar-tracker]")!;
        Assert.Equal("Water 3/8", mark.GetAttribute("aria-label"));
        Assert.Contains("3/8", mark.TextContent);
        Assert.Contains("💧", mark.TextContent);
    }

    [Fact]
    public void The_background_tracker_tints_the_whole_day_with_the_level_color_and_keeps_today()
    {
        var mood = AddMood(background: true);
        var sad = mood.Options[0];
        Sync(Tracker.LogAsync(mood.Id, optionId: sad.Id, at: Morning));

        var cut = Render<CalendarPage>();

        var today = cut.Find("[data-date='2026-11-16']");
        Assert.Contains("tinted", today.ClassName);
        Assert.Contains("today", today.ClassName);
        Assert.Contains($"--day-c:{sad.Color}", today.GetAttribute("style"));
        Assert.Contains("--day-k:1", today.GetAttribute("style"));
        Assert.Empty(today.QuerySelectorAll(".cal-dot")); // the tint says it already
        Assert.Contains("Mood", today.GetAttribute("aria-label"));

        var other = cut.Find("[data-date='2026-11-15']");
        Assert.DoesNotContain("tinted", other.ClassName);
        Assert.Null(other.GetAttribute("style"));
    }

    [Fact]
    public void A_quantity_background_gets_stronger_toward_the_goal_also_in_the_week()
    {
        var water = AddWater(hidden: true); // tints even when hidden from the calendar
        water.CalendarBackground = true;
        Sync(Tracker.SaveActivityAsync(water));
        for (var i = 0; i < 4; i++)
        {
            Sync(Tracker.LogAsync(water.Id, 1, at: Morning));
        }

        Nav.NavigateTo("calendar?view=week&date=2026-11-16");
        var cut = Render<CalendarPage>();

        var monday = cut.Find(".week-col[data-date='2026-11-16']");
        Assert.Contains("tinted", monday.ClassName);
        Assert.Contains($"--day-c:{water.Color};--day-k:0.68", monday.GetAttribute("style"));
        Assert.Empty(monday.QuerySelectorAll("[data-testid=calendar-tracker]"));
    }

    [Fact]
    public void An_inactive_background_tracker_tints_nothing()
    {
        var mood = AddMood(background: true);
        Sync(Tracker.LogAsync(mood.Id, optionId: mood.Options[0].Id, at: Morning));
        Sync(Tracker.SetTrackerActiveAsync(mood.Id, false));

        var cut = Render<CalendarPage>();

        Assert.Empty(cut.FindAll(".month-day.tinted"));
        Assert.Single(cut.Find("[data-date='2026-11-16']").QuerySelectorAll(".cal-dot")); // its history stays
    }
}
