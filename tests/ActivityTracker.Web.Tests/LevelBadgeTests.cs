using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

public class LevelBadgeTests : WebTestBase
{
    private void DoTasks(int count)
    {
        for (var i = 0; i < count; i++)
        {
            var task = Sync(Tracker.AddTaskAsync($"Task {i}", plannedDay: Today));
            Sync(Tracker.SetTaskDoneAsync(task.Id, true));
        }
    }

    [Fact]
    public void Today_shows_the_level_in_its_header()
    {
        var cut = Render<Home>();

        var badge = cut.Find(".page-head [data-testid=xp-level]");
        Assert.Equal("Lv 1", badge.QuerySelector(".level-num")!.TextContent);
        Assert.Equal("Level 1, 0 of 100 XP to level 2", badge.GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-testid=xp-panel]"));
    }

    [Fact]
    public void A_tap_shows_the_xp_of_today_and_where_it_came_from()
    {
        DoTasks(3);
        var cut = Render<LevelBadge>();

        cut.Find("[data-testid=xp-level]").Click();

        Assert.Equal("true", cut.Find("[data-testid=xp-level]").GetAttribute("aria-expanded"));
        Assert.Equal("+30 XP today", cut.Find("[data-testid=xp-today]").TextContent);
        Assert.Equal("30 / 100 XP · 70 to level 2", cut.Find("[data-testid=xp-progress]").TextContent);
        Assert.Equal("Tasks30 XP", cut.Find("[data-testid=xp-sources] li").TextContent);
        Assert.Contains("How XP works", cut.Find(".xp-rules summary").TextContent);

        cut.Find("[data-testid=xp-level]").Click();
        Assert.Empty(cut.FindAll("[data-testid=xp-panel]"));
    }

    [Fact]
    public void The_level_follows_ticking_and_unticking_a_task()
    {
        DoTasks(10);
        var cut = Render<LevelBadge>();
        cut.WaitForAssertion(() => Assert.Equal("Lv 2", cut.Find(".level-num").TextContent));

        Sync(Tracker.SetTaskDoneAsync(Tracker.Tasks[0].Id, false));

        cut.WaitForAssertion(() => Assert.Equal("Lv 1", cut.Find(".level-num").TextContent));
    }

    [Fact]
    public void The_daily_cap_shows_in_the_breakdown()
    {
        DoTasks(20);
        var cut = Render<LevelBadge>();

        cut.Find("[data-testid=xp-level]").Click();

        Assert.Equal($"+{XpRules.Default.DailyCap} XP today", cut.Find("[data-testid=xp-today]").TextContent);
        Assert.Contains(cut.FindAll("[data-testid=xp-sources] li"), li => li.TextContent == "Over the daily cap−50 XP");
    }
}
