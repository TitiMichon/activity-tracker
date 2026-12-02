using ActivityTracker.Core.Models;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>
/// Trackers on the calendar (#101, #115): dots at the bottom of the month's days, a placeholder per tracker under the
/// week's activities, the background tracker's tint in the month, and today highlighted in the week (#130).
/// </summary>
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
    public void Month_dots_sit_at_the_bottom_under_the_activities_only_on_logged_days()
    {
        var mood = AddMood();
        var sport = Add(Check("Sport"));
        Sync(Tracker.LogAsync(sport.Id, at: Morning));
        Sync(Tracker.LogAsync(mood.Id, optionId: mood.Options[0].Id, at: Morning));

        var cut = Render<CalendarPage>();

        var today = cut.Find("[data-date='2026-11-16']");
        Assert.Equal(["month-head", "month-icons", "month-trackers"], today.Children.Select(c => c.ClassName));
        Assert.Single(today.QuerySelectorAll(".month-trackers [data-testid=calendar-tracker-dot]"));
        Assert.Empty(cut.Find("[data-date='2026-11-15']").QuerySelectorAll(".month-trackers"));
    }

    [Fact]
    public void A_tracker_hidden_from_the_calendar_shows_nowhere_on_it()
    {
        var water = AddWater(hidden: true);
        Sync(Tracker.LogAsync(water.Id, 1, at: Morning));

        var cut = Render<CalendarPage>();
        Assert.Empty(cut.Find("[data-date='2026-11-16']").QuerySelectorAll(".cal-dot"));

        Nav.NavigateTo("calendar?view=week&date=2026-11-16");
        cut = Render<CalendarPage>();
        Assert.Empty(cut.FindAll("[data-testid=calendar-tracker]"));
    }

    [Fact]
    public void The_filter_lists_activities_only_and_leaves_the_trackers_on_the_days()
    {
        var mood = AddMood();
        var sport = Add(Check("Sport"));
        Sync(Tracker.LogAsync(mood.Id, optionId: mood.Options[0].Id, at: Morning));

        Nav.NavigateTo($"calendar?activity={sport.Id}");
        var cut = Render<CalendarPage>();

        var options = cut.FindAll("[data-testid=calendar-filter] option").Select(o => o.TextContent).ToList();
        Assert.Contains(options, o => o.Contains("Sport"));
        Assert.DoesNotContain(options, o => o.Contains("Mood"));
        Assert.Single(cut.Find("[data-date='2026-11-16']").QuerySelectorAll("[data-testid=calendar-tracker-dot]"));
    }

    [Fact]
    public void The_week_shows_one_placeholder_per_tracker_under_the_activities()
    {
        var water = AddWater();
        var sport = Add(Check("Sport"));
        Sync(Tracker.LogAsync(sport.Id, at: Morning));
        for (var i = 0; i < 3; i++)
        {
            Sync(Tracker.LogAsync(water.Id, 1, at: Morning));
        }

        Nav.NavigateTo("calendar?view=week&date=2026-11-16");
        var cut = Render<CalendarPage>();

        var monday = cut.Find(".week-col[data-date='2026-11-16']");
        Assert.Single(monday.QuerySelectorAll(".week-item")); // Sport; the water entries are the placeholder
        Assert.Equal("week-trackers", monday.Children[^1].ClassName); // under the activities
        var mark = monday.QuerySelector("[data-testid=calendar-tracker]")!;
        Assert.Equal("Water 3", mark.GetAttribute("aria-label"));
        Assert.Equal(water.Icon + "3", mark.TextContent.Replace(" ", "").Trim());
        Assert.Contains($"--c:{water.Color}", mark.GetAttribute("style"));
        Assert.DoesNotContain("empty", mark.ClassName);

        // Every day has the placeholder, faded while nothing is logged.
        var tuesday = cut.Find(".week-col[data-date='2026-11-17'] [data-testid=calendar-tracker]");
        Assert.Contains("empty", tuesday.ClassName);
        Assert.Equal(water.Icon, tuesday.TextContent.Trim());
    }

    [Fact]
    public void A_placeholder_shows_the_name_without_an_icon_and_the_level_emoji_or_a_check()
    {
        var mood = AddMood();
        mood.Icon = "";
        mood.Options[^1].Icon = "\U0001F604";
        Sync(Tracker.SaveActivityAsync(mood));
        var stretch = Check("Stretch");
        stretch.IsTracker = true;
        stretch.Icon = "🧘";
        Add(stretch);
        var great = mood.Options[^1];
        Sync(Tracker.LogAsync(mood.Id, optionId: great.Id, at: Morning));
        Sync(Tracker.LogAsync(stretch.Id, at: Morning));

        Nav.NavigateTo("calendar?view=week&date=2026-11-16");
        var cut = Render<CalendarPage>();

        var marks = cut.FindAll(".week-col[data-date='2026-11-16'] [data-testid=calendar-tracker]");
        var moodMark = marks.Single(m => m.TextContent.Contains("Mood"));
        Assert.Contains(great.Icon!, moodMark.QuerySelector(".cal-tracker-value")!.TextContent);
        var stretchMark = marks.Single(m => m.TextContent.Contains("🧘"));
        Assert.Equal("✓", stretchMark.QuerySelector(".cal-tracker-value")!.TextContent);
        Assert.Equal("Stretch ✓", stretchMark.GetAttribute("aria-label"));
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
    public void A_quantity_background_gets_stronger_toward_the_goal_in_the_month_but_never_tints_the_week()
    {
        var water = AddWater(hidden: true); // tints even when hidden from the calendar
        water.CalendarBackground = true;
        Sync(Tracker.SaveActivityAsync(water));
        for (var i = 0; i < 4; i++)
        {
            Sync(Tracker.LogAsync(water.Id, 1, at: Morning));
        }

        var cut = Render<CalendarPage>();
        var day = cut.Find(".month-day[data-date='2026-11-16']");
        Assert.Contains("tinted", day.ClassName);
        Assert.Contains($"--day-c:{water.Color};--day-k:0.68", day.GetAttribute("style"));

        // The week has no tracker tint (#130): only today stands out.
        Nav.NavigateTo("calendar?view=week&date=2026-11-16");
        cut = Render<CalendarPage>();
        Assert.Empty(cut.FindAll(".week-col.tinted"));
        Assert.All(cut.FindAll(".week-col"), c => Assert.Null(c.GetAttribute("style")));
        Assert.Empty(cut.Find(".week-col[data-date='2026-11-16']").QuerySelectorAll("[data-testid=calendar-tracker]")); // hidden: no placeholder
    }

    [Fact]
    public void The_week_highlights_today_only()
    {
        var sport = Add(Check("Sport", Frequency.Daily)); // planned every day, not done yet

        Nav.NavigateTo("calendar?view=week&date=2026-11-16");
        var cut = Render<CalendarPage>();

        var today = cut.Find(".week-col[data-date='2026-11-16']");
        Assert.Contains("today", today.ClassName);
        Assert.Equal("date", today.GetAttribute("aria-current"));
        Assert.Single(cut.FindAll(".week-col.today"));
        Assert.Single(cut.FindAll(".week-col[aria-current]"));

        // A planned activity keeps its "planned" look; app.css shows it at full opacity on today only.
        Assert.Contains("planned", today.QuerySelector(".week-item")!.ClassName);
        Assert.Contains("planned", cut.Find(".week-col[data-date='2026-11-17'] .week-item").ClassName);
        Assert.Contains(sport.Name, today.QuerySelector(".week-item")!.TextContent);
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
