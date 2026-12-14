using ActivityTracker.UI.Components;
using ActivityTracker.UI.Layout;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Navigation (#128): Settings left the tab bar for an icon in Today's header; Todo is a tab.</summary>
public class NavigationTests : WebTestBase
{
    [Fact]
    public void The_tabs_are_today_calendar_todo_and_activities()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        var tabs = cut.FindAll(".nav a");
        Assert.Equal(["Today", "Calendar", "Todo", "Activities"], tabs.Select(t => t.TextContent.Trim())); // trackers are in Activities (#339)
        Assert.Equal(["", "calendar", "todo", "activities"], tabs.Select(t => t.GetAttribute("href")));
    }

    [Fact]
    public void The_tabs_show_Titis_pixel_art()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        Assert.EndsWith("img/tab-today.png", cut.Find("[data-testid=tab-today-icon]").GetAttribute("src"));

        Assert.EndsWith("img/tab-todo.png", cut.Find("[data-testid=tab-todo-icon]").GetAttribute("src"));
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
    public void Day_digits_fill_the_page_of_the_calendar()
    {
        // Titi's pixel digits (#238), each pixel a 2×2 square: 1 pixel in from the frame and 1 apart (#244).
        var squares = CalendarTabIcon.DigitsPath(12).Split('M', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s[..s.IndexOf('h')].Split(' ').Select(int.Parse).ToArray()).ToList();
        var one = PixelNumber.Path("1").Split('M', StringSplitOptions.RemoveEmptyEntries).Length;

        Assert.Equal(PixelNumber.Path("12").Split('M', StringSplitOptions.RemoveEmptyEntries).Length, squares.Count);
        Assert.All(squares, s => Assert.InRange(s[1], 13, 29)); // 1 pixel under the band too (#250)
        Assert.All(squares.Take(one), s => Assert.InRange(s[0], 2, 14));
        Assert.All(squares.Skip(one), s => Assert.InRange(s[0], 17, 29));
        Assert.StartsWith("M8 13h2v2h-2z", CalendarTabIcon.DigitsPath(12));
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

    [Fact]
    public void A_page_asked_before_the_layout_opens_once_it_is_there()
    {
        // The home screen widget (#341) asks for a list while the app is still starting.
        Links.Open("todo/today");

        Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        Assert.EndsWith("/todo/today", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task A_page_asked_while_the_app_runs_opens_at_once()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        Links.Open("todo/backlog");

        Assert.EndsWith("/todo/backlog", Services.GetRequiredService<NavigationManager>().Uri);
        await DisposeComponentsAsync();
        Links.Open("calendar");
        Assert.EndsWith("/todo/backlog", Services.GetRequiredService<NavigationManager>().Uri); // kept for the next layout
    }
}
