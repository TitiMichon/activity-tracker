using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Layout;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>Rewards you can see (#235): the coins still to earn, and what floats up when something is earned.</summary>
public class RewardFeedbackTests : WebTestBase
{
    [Fact]
    public void Each_tracker_s_week_ends_with_its_coin()
    {
        var water = Add(new Activity { Name = "Water", Kind = ActivityKind.Check, IsTracker = true, StartDate = Today.AddDays(-30) });

        var cut = Render<TrackerWeekView>();

        var coin = cut.Find("[data-testid=tracker-week-row] .tw-coin [data-testid=coin]");
        Assert.Equal(nameof(CoinState.Possible), coin.GetAttribute("data-state")); // Today is the Monday: nothing missed yet
        Assert.Contains(water.Name, coin.GetAttribute("aria-label"));
    }

    [Fact]
    public void An_activity_planned_today_shows_the_gold_it_can_give()
    {
        Add(new Activity { Name = "Sport", Kind = ActivityKind.Check, StartDate = Today.AddDays(-30), Schedule = new Schedule { Frequency = Frequency.Daily } });

        var cut = Render<DayList>();

        Assert.Single(cut.FindAll("[data-testid=day-activity] [data-testid=coin]"));
    }

    [Fact]
    public async Task Earning_XP_floats_it_up()
    {
        Render<MainLayout>(p => p.Add(l => l.Body, (Microsoft.AspNetCore.Components.RenderFragment)(b => b.AddContent(0, "page"))));
        var task = await Tracker.AddTaskAsync("Buy milk");

        await Tracker.SetTaskDoneAsync(task.Id, true);

        var pop = JSInterop.Invocations.Single(i => i.Identifier == "tracker.popReward");
        Assert.Equal(new object[] { Rewards.TodoXp + Rewards.ActiveDayXp, 0 }, pop.Arguments);
    }
}
