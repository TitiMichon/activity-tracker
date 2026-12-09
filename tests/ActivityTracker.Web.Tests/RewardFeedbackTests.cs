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
    public void An_activity_s_card_shows_the_gold_it_can_give_and_today_does_not()
    {
        var sport = Add(new Activity { Name = "Sport", Kind = ActivityKind.Check, StartDate = Today.AddDays(-30), Schedule = new Schedule { Frequency = Frequency.Daily } });

        Assert.Single(Render<ActivityList>().FindAll("[data-testid=activity-row] .activity-coin [data-testid=coin]"));
        Assert.Empty(Render<DayList>().FindAll("[data-testid=coin]"));

        Sync(Tracker.LogAsync(sport.Id));
        Assert.Empty(Render<ActivityList>().FindAll("[data-testid=coin]")); // earned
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

    [Fact]
    public async Task An_objective_met_waits_on_its_card_for_a_tap_and_gives_gold_and_XP()
    {
        Render<MainLayout>(p => p.Add(l => l.Body, (Microsoft.AspNetCore.Components.RenderFragment)(b => b.AddContent(0, "page"))));
        var gym = Add(new Activity { Name = "Gym", Kind = ActivityKind.Check, StartDate = Today.AddDays(-30), Goal = new Goal { Period = GoalPeriod.Week, Target = 1 } });

        await Tracker.LogAsync(gym.Id);
        var gold = Tracker.Progress().Gold;
        Assert.Equal(Rewards.ActivityGold, JSInterop.Invocations.Last(i => i.Identifier == "tracker.popReward").Arguments[1]); // not the objective's yet

        var list = Render<ActivityList>();
        list.Find("[data-testid=coin-collect]").Click();

        var pop = JSInterop.Invocations.Last(i => i.Identifier == "tracker.popReward");
        Assert.Equal(new object[] { Rewards.WeeklyObjectiveXp, Rewards.WeeklyObjectiveGold }, pop.Arguments);
        Assert.Equal(gold + Rewards.WeeklyObjectiveGold, Tracker.Progress().Gold);
        list.WaitForAssertion(() => Assert.Empty(list.FindAll("[data-testid=coin-collect]")));
    }

    [Fact]
    public void The_first_log_of_any_activity_gives_its_gold()
    {
        var apply = Add(new Activity { Name = "Apply", Kind = ActivityKind.Quantity, StartDate = Today.AddDays(-30),
            Goal = new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Sum, Target = 5 } });

        Sync(Tracker.LogAsync(apply.Id, 1));
        Sync(Tracker.LogAsync(apply.Id, 1));

        Assert.Equal(Rewards.ActivityGold, Tracker.Progress().Gold); // once a day, not done yet
    }

    [Fact]
    public void An_activity_done_on_today_stays_where_it_is()
    {
        var first = Add(new Activity { Name = "Apply", Kind = ActivityKind.Check, StartDate = Today.AddDays(-30), SortOrder = 0, Schedule = new Schedule { Frequency = Frequency.Daily } });
        Add(new Activity { Name = "Read", Kind = ActivityKind.Check, StartDate = Today.AddDays(-30), SortOrder = 1, Schedule = new Schedule { Frequency = Frequency.Daily } });
        var cut = Render<DayList>();

        Sync(Tracker.LogAsync(first.Id));

        cut.WaitForAssertion(() => Assert.Equal(["Apply", "Read"], cut.FindAll(".day-activity-name").Select(n => n.TextContent)));
        Assert.Equal(["Read", "Apply"], Render<DayList>().FindAll(".day-activity-name").Select(n => n.TextContent)); // back on the tab: done last
    }
}
