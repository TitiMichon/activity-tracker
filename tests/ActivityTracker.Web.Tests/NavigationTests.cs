using ActivityTracker.UI.Components;
using ActivityTracker.UI.Layout;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace ActivityTracker.Web.Tests;

/// <summary>Navigation (#128): Settings left the tab bar for an icon in Today's header; Todo is a tab.</summary>
public class NavigationTests : WebTestBase
{
    [Fact]
    public void The_tabs_are_today_calendar_todo_track_and_activities()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        var tabs = cut.FindAll(".nav a");
        Assert.Equal(["Today", "Calendar", "Todo", "Track", "Activities"], tabs.Select(t => t.TextContent.Trim()));
        Assert.Equal(["", "calendar", "todo", "track", "activities"], tabs.Select(t => t.GetAttribute("href")));
    }

    [Fact]
    public void The_tabs_show_Titis_pixel_art()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        Assert.EndsWith("img/tab-today.png", cut.Find("[data-testid=tab-today-icon]").GetAttribute("src"));

        Assert.EndsWith("img/tab-todo.png", cut.Find("[data-testid=tab-todo-icon]").GetAttribute("src"));
        Assert.EndsWith("img/tab-track.png", cut.Find("[data-testid=tab-track-icon]").GetAttribute("src"));
        Assert.EndsWith("img/tab-activities.png", cut.Find("[data-testid=tab-activities-icon]").GetAttribute("src"));
    }

    [Fact]
    public void The_calendar_tab_shows_the_day_of_the_month()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        var icon = cut.Find("[data-testid=tab-calendar-icon]");
        Assert.Equal(Tracker.Today.Day.ToString(System.Globalization.CultureInfo.InvariantCulture), icon.GetAttribute("data-day"));
        Assert.Equal(CalendarTabIcon.DigitsPath(Tracker.Today.Day), icon.QuerySelector("path")!.GetAttribute("d"));
    }

    [Fact]
    public void Day_digits_sit_in_the_two_slots_of_the_calendar()
    {
        // "1" is 10 pixels of the font, "2" is 14: each a 2×2 square, the first in the left slot, the second in the right.
        var squares = CalendarTabIcon.DigitsPath(12).Split('M', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s[..s.IndexOf('h')].Split(' ').Select(int.Parse).ToArray()).ToList();

        Assert.Equal(24, squares.Count);
        Assert.All(squares, s => Assert.InRange(s[1], 15, 27));
        Assert.All(squares.Take(10), s => Assert.InRange(s[0], 4, 12));
        Assert.All(squares.Skip(10), s => Assert.InRange(s[0], 18, 26));
        Assert.StartsWith("M8 15h2v2h-2z", CalendarTabIcon.DigitsPath(12));
        Assert.NotEqual(CalendarTabIcon.DigitsPath(7), CalendarTabIcon.DigitsPath(70));
    }

    [Fact]
    public void Today_opens_settings_from_its_header()
    {
        var cut = Render<Home>();

        var link = cut.Find(".page-head [data-testid=settings-link]");
        Assert.Equal("settings", link.GetAttribute("href"));
        Assert.Equal("Settings", link.GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-testid=update-dot]"));
    }
}