using ActivityTracker.Core.Gamification;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>Today's header (#210): level, XP gauge and gold, from the history.</summary>
public class PlayerBarTests : WebTestBase
{
    [Fact]
    public void A_new_player_is_level_1_with_nothing()
    {
        var bar = Render<PlayerBar>();

        Assert.Equal("LVL.1", bar.Find("[data-testid=player-level]").TextContent);
        Assert.Equal("0/100", bar.Find("[data-testid=player-xp]").TextContent);
        Assert.Contains("0", bar.Find("[data-testid=player-gold]").TextContent);
        Assert.Equal("0", bar.Find("[data-testid=xp-bar]").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public async Task Checking_a_to_do_fills_the_gauge_at_once()
    {
        var bar = Render<PlayerBar>();
        var task = await Tracker.AddTaskAsync("Buy milk");

        await Tracker.SetTaskDoneAsync(task.Id, true);

        bar.WaitForAssertion(() => Assert.Equal($"{Rewards.TodoXp + Rewards.ActiveDayXp}/100", bar.Find("[data-testid=player-xp]").TextContent));
        Assert.Contains("width:3%", bar.Find(".xp-fill").GetAttribute("style"));
    }

    [Fact]
    public void Today_shows_the_player_bar()
    {
        var home = Render<Home>();

        Assert.NotNull(home.Find("[data-testid=player]"));
    }
}
