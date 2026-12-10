using ActivityTracker.Core.Models;
using ActivityTracker.UI.Layout;
using ActivityTracker.UI.Pages;
using ActivityTracker.UI.Platform;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Windows app (#302): a small window with today's to-dos, over the other windows, or the whole app.</summary>
public class DesktopWindowTests : WebTestBase
{
    [Fact]
    public void Browsers_and_phones_have_no_small_window_button()
    {
        var cut = RenderToday();

        Assert.Empty(cut.FindAll("[data-testid=mini-open]"));
    }

    [Fact]
    public void The_windows_app_shrinks_to_its_small_window_from_today()
    {
        AppWindow.CanCompact = true;
        var cut = RenderToday();

        cut.Find("[data-testid=mini-open]").Click();

        Assert.Equal(["compact"], AppWindow.Calls);
        Assert.EndsWith("/mini", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void The_small_window_shows_todays_todos_and_opens_the_whole_app()
    {
        Sync(Tracker.AddTaskAsync("Water the begonia", TodoList.TodayId));
        var cut = Render<MiniPage>();

        Assert.Contains("Water the begonia", cut.Find("[data-testid=mini] [data-testid=day-todo]").TextContent);

        cut.Find("[data-testid=mini-expand]").Click();

        Assert.Equal(["expand"], AppWindow.Calls);
        Assert.Equal("http://localhost/", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void The_small_window_has_no_tabs_and_no_theme()
    {
        Sync(Tracker.ApplyThemeAsync(TestTheme));
        Services.GetRequiredService<NavigationManager>().NavigateTo(MiniPage.Path);

        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        Assert.Contains("mini", cut.Find(".app").ClassList);
        Assert.Empty(cut.FindAll(".nav"));
        Assert.Empty(cut.FindAll("[data-testid=theme-layers]"));
    }

    [Fact]
    public void The_whole_app_keeps_its_tabs_and_theme()
    {
        Sync(Tracker.ApplyThemeAsync(TestTheme));

        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        Assert.DoesNotContain("mini", cut.Find(".app").ClassList);
        Assert.NotEmpty(cut.FindAll(".nav a"));
        Assert.NotEmpty(cut.FindAll("[data-testid=theme-layers]"));
    }
}

/// <summary>A window that records what it was asked.</summary>
public sealed class FakeAppWindow : IAppWindow
{
    public bool CanCompact { get; set; }

    public List<string> Calls { get; } = [];

    public Task CompactAsync()
    {
        Calls.Add("compact");
        return Task.CompletedTask;
    }

    public Task ExpandAsync()
    {
        Calls.Add("expand");
        return Task.CompletedTask;
    }
}
