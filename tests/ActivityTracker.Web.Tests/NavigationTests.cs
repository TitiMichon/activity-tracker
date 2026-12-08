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
    public void Todo_and_activities_tabs_show_Titis_pixel_art()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        Assert.EndsWith("img/tab-todo.png", cut.Find("[data-testid=tab-todo-icon]").GetAttribute("src"));
        Assert.EndsWith("img/tab-activities.png", cut.Find("[data-testid=tab-activities-icon]").GetAttribute("src"));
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