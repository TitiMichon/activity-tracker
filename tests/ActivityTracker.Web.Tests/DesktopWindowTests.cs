using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Layout;
using ActivityTracker.UI.Pages;
using ActivityTracker.UI.Platform;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Windows app (#302, #306): a small window with the to-do lists, over the other windows, or the whole app.</summary>
public class DesktopWindowTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<MainLayout> RenderLayout() =>
        Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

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
    }

    [Fact]
    public void The_small_window_shows_todays_todos_and_opens_or_hides_the_app()
    {
        Sync(Tracker.AddTaskAsync("Water the begonia", TodoList.TodayId));
        var cut = Render<MiniPage>();

        Assert.Contains("Water the begonia", cut.Find("[data-testid=mini] [data-testid=day-todo]").TextContent);

        cut.Find("[data-testid=mini-expand]").Click();
        cut.Find("[data-testid=mini-hide]").Click();

        Assert.Equal(["expand", "hide"], AppWindow.Calls);
    }

    [Fact]
    public async Task The_small_window_moves_from_its_top_bar()
    {
        AppWindow.CanCompact = true;
        var drag = JSInterop.SetupVoid("tracker.dragWindow", _ => true);
        drag.SetVoidResult();
        var cut = Render<MiniPage>();

        cut.WaitForAssertion(() => Assert.Single(drag.Invocations)); // the whole top bar (the page skips its buttons)
        Assert.Equal("mini-move", cut.Find(".overlay-bar").GetAttribute("data-testid"));
        await cut.InvokeAsync(() =>
        {
            cut.Instance.MoveStart();
            cut.Instance.Moving();
            cut.Instance.MoveEnd();
        });
        Assert.Equal(["move start", "moving", "move end"], AppWindow.Calls);
    }

    [Fact]
    public void The_small_window_goes_through_the_lists_but_not_the_routines()
    {
        var work = Sync(Tracker.CreateListAsync("Work", null, null));
        Sync(Tracker.AddTaskAsync("Send the report", work.Id));
        Sync(Tracker.CreateRoutineAsync("Plants", "🌿", null));
        var cut = Render<MiniPage>();
        var count = Tracker.TodoLists.Count(l => l.Routine is null);
        Assert.Equal(count, cut.FindAll(".overlay-dot").Count);

        var names = new List<string>();
        for (var i = 0; i < count; i++)
        {
            names.Add(cut.Find("[data-testid=mini] .today-todo-name").TextContent.Trim());
            cut.Find("[data-testid=mini-next]").Click();
        }

        Assert.Equal("To do", names[0]);
        Assert.Contains("Work", names);
        Assert.DoesNotContain(names, n => n.Contains("Plants"));
        Assert.Equal("To do", cut.Find("[data-testid=mini] .today-todo-name").TextContent.Trim()); // round again

        cut.Find("[data-testid=mini-prev]").Click();
        Assert.Equal(names[^1], cut.Find("[data-testid=mini] .today-todo-name").TextContent.Trim());

        cut.Find("[data-testid=mini]").KeyDown("ArrowRight");
        Assert.Equal("To do", cut.Find("[data-testid=mini] .today-todo-name").TextContent.Trim());
        var workAt = names.IndexOf("Work");
        for (var i = 0; i < workAt; i++)
        {
            cut.Find("[data-testid=mini]").KeyDown("ArrowRight");
        }

        Assert.Contains("Send the report", cut.Find("[data-testid=mini-list]").TextContent);
    }

    [Fact]
    public void The_layout_follows_the_window()
    {
        RenderLayout();

        AppWindow.Raise(compact: true);
        Assert.EndsWith("/mini", Nav.Uri);

        AppWindow.Raise(compact: false);
        Assert.Equal("http://localhost/", Nav.Uri);
    }

    [Fact]
    public void The_small_window_has_no_tabs_and_no_theme()
    {
        Sync(Tracker.ApplyThemeAsync(TestTheme));
        Nav.NavigateTo(MiniPage.Path);

        var cut = RenderLayout();

        Assert.Contains("mini", cut.Find(".app").ClassList);
        Assert.Empty(cut.FindAll(".nav"));
        Assert.Empty(cut.FindAll("[data-testid=theme-layers]"));
    }

    [Fact]
    public async Task The_small_window_offers_updates_too()
    {
        Updater.IsSupported = true;
        Services.AddSingleton<IKeyValueStorage>(new MemoryKeyValueStorage());
        Releases.Add("v99.0.0");
        await Services.GetRequiredService<ActivityTracker.UI.Services.UpdateService>().CheckAsync();
        Nav.NavigateTo(MiniPage.Path);

        var cut = RenderLayout();

        Assert.Contains("v99.0.0", cut.Find("[data-testid=update-banner]").TextContent);
    }

    [Fact]
    public void The_windows_app_downloads_the_releases_zip()
    {
        Assert.Equal("https://github.com/TitiMichon/activity-tracker/releases/download/v2.22.0/activity-tracker-v2.22.0-windows.zip",
            ActivityTracker.UI.Services.GitHubReleaseFeed.WindowsZipUrl("v2.22.0"));
    }

    [Fact]
    public void The_whole_app_keeps_its_tabs_and_theme()
    {
        Sync(Tracker.ApplyThemeAsync(TestTheme));

        var cut = RenderLayout();

        Assert.DoesNotContain("mini", cut.Find(".app").ClassList);
        Assert.NotEmpty(cut.FindAll(".nav a"));
        Assert.NotEmpty(cut.FindAll("[data-testid=theme-layers]"));
    }

    [Fact]
    public void Only_the_windows_app_offers_its_shortcut_and_startup()
    {
        Assert.Empty(Render<WindowsSettings>().FindAll("[data-testid=windows-settings]"));

        AppWindow.CanCompact = true;

        Assert.Single(Render<WindowsSettings>().FindAll("[data-testid=windows-settings]"));
    }

    [Fact]
    public void Settings_start_the_windows_app_with_windows()
    {
        AppWindow.CanCompact = true;
        var cut = Render<WindowsSettings>();

        cut.Find("[data-testid=windows-startup]").Change(true);
        cut.Find("[data-testid=windows-startup]").Change(false);

        Assert.Equal(["startup on", "startup off"], AppWindow.Calls);
    }

    [Fact]
    public void Settings_put_a_shortcut_on_the_desktop()
    {
        AppWindow.CanCompact = true;
        var cut = Render<WindowsSettings>();

        cut.Find("[data-testid=windows-shortcut]").Click();
        cut.Find("[data-testid=windows-start-menu]").Click();

        Assert.Equal(["shortcut", "start menu"], AppWindow.Calls);
    }
}

/// <summary>A window that records what it was asked, and says it changed like the Windows app's.</summary>
public sealed class FakeAppWindow : IAppWindow
{
    public bool CanCompact { get; set; }

    public List<string> Calls { get; } = [];

    public event Action<bool>? Changed;

    public void Raise(bool compact) => Changed?.Invoke(compact);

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

    public Task HideAsync()
    {
        Calls.Add("hide");
        return Task.CompletedTask;
    }

    public void MoveStart() => Calls.Add("move start");

    public void Moving() => Calls.Add("moving");

    public void MoveEnd() => Calls.Add("move end");

    public bool StartsWithWindows { get; private set; }

    public bool ShortcutWorks { get; set; } = true;

    public Task SetStartsWithWindowsAsync(bool on)
    {
        StartsWithWindows = on;
        Calls.Add(on ? "startup on" : "startup off");
        return Task.CompletedTask;
    }

    public Task<bool> AddDesktopShortcutAsync()
    {
        Calls.Add("shortcut");
        return Task.FromResult(ShortcutWorks);
    }

    public Task<bool> AddStartMenuShortcutAsync()
    {
        Calls.Add("start menu");
        return Task.FromResult(ShortcutWorks);
    }
}
