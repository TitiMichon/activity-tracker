using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The coins still to earn, and what a change earned (#235).</summary>
public class CoinsTests
{
    private static readonly Activity Water = new() { Name = "Water", IsTracker = true, StartDate = Monday.AddDays(-30) };

    private static Entry Log(Activity a, DateOnly day) => new() { ActivityId = a.Id, Timestamp = day.ToDateTime(new TimeOnly(10, 0)) };

    private static TrackerData Logged(params int[] days) =>
        new() { Activities = [Water], Entries = days.Select(d => Log(Water, Monday.AddDays(d))).ToList() };

    [Fact]
    public void A_week_with_every_day_so_far_logged_can_still_give_its_coin()
    {
        Assert.Equal(CoinState.Possible, Coins.TrackerWeek(Logged(0, 1), Water.Id, Monday, Monday.AddDays(2)));
        Assert.Equal(CoinState.Possible, Coins.TrackerWeek(Logged(), Water.Id, Monday, Monday));
    }

    [Fact]
    public void A_missed_day_loses_the_week_s_coin()
    {
        Assert.Equal(CoinState.Lost, Coins.TrackerWeek(Logged(0, 2), Water.Id, Monday, Monday.AddDays(2)));
        Assert.Equal(CoinState.Lost, Coins.TrackerWeek(Logged(0, 1, 2), Water.Id, Monday, Monday.AddDays(10)));
    }

    [Fact]
    public void Seven_days_in_a_row_earn_it_and_a_week_to_come_has_none()
    {
        Assert.Equal(CoinState.Earned, Coins.TrackerWeek(Logged(0, 1, 2, 3, 4, 5, 6), Water.Id, Monday, Monday.AddDays(6)));
        Assert.Equal(CoinState.None, Coins.TrackerWeek(Logged(), Water.Id, Monday.AddDays(7), Monday));
    }

    [Fact]
    public void An_activity_planned_today_gives_gold_until_done()
    {
        var sport = Check("Sport", Frequency.Daily);
        var data = new TrackerData { Activities = [sport] };
        Assert.Equal(CoinState.Possible, Coins.ActivityToday(data, sport, Rewards.Compute(data, Monday), Monday));

        data.Entries.Add(Log(sport, Monday));
        Assert.Equal(CoinState.Earned, Coins.ActivityToday(data, sport, Rewards.Compute(data, Monday), Monday));
    }

    [Fact]
    public void An_activity_without_a_schedule_gives_gold_once_done_any_day()
    {
        var reading = Check("Reading");
        var data = new TrackerData { Activities = [reading] };
        Assert.Equal(CoinState.Possible, Coins.ActivityToday(data, reading, Rewards.Compute(data, Monday), Monday));

        data.Entries.Add(Log(reading, Monday));
        var rewards = Rewards.Compute(data, Monday);
        Assert.Equal(CoinState.Earned, Coins.ActivityToday(data, reading, rewards, Monday));
        Assert.Equal((0, Rewards.ActivityGold), (rewards.Where(r => r.Source == RewardSource.Activity).Sum(r => r.Xp), rewards.Sum(r => r.Gold)));
    }

    [Fact]
    public void A_weekly_objective_not_met_yet_can_still_give_gold()
    {
        var gym = Check("Gym");
        gym.Goal = new Goal { Period = GoalPeriod.Week, Target = 2 };
        var data = new TrackerData { Activities = [gym], Entries = [Log(gym, Monday)] };
        Assert.Equal(CoinState.Possible, Coins.Objective(data, gym, Rewards.Compute(data, Monday), Monday));

        data.Entries.Add(Log(gym, Monday.AddDays(1)));
        data.Claims.Add(new Claim { Id = Rewards.ClaimId(gym.Id, Monday) });
        var today = Monday.AddDays(1);
        Assert.Equal(CoinState.Earned, Coins.Objective(data, gym, Rewards.Compute(data, today), today));
    }

    [Fact]
    public void Sessions_give_gold_until_the_weekly_objective_is_met_then_none_until_next_week()
    {
        var monday = new DateOnly(2026, 12, 14); // after the rule came (#269)
        var gym = Check("Gym");
        gym.StartDate = monday.AddDays(-30);
        gym.Goal = new Goal { Period = GoalPeriod.Week, Target = 2 };
        var data = new TrackerData { Activities = [gym], Entries = [Log(gym, monday), Log(gym, monday.AddDays(1))] };
        int Gold(DateOnly day) => Rewards.Compute(data, day).Where(r => r.Source == RewardSource.Activity && r.Date == day).Sum(r => r.Gold);

        Assert.Equal(Rewards.ActivityGold, Gold(monday));
        Assert.Equal(Rewards.ActivityGold, Gold(monday.AddDays(1))); // the session that meets it still gives its coin
        var wednesday = monday.AddDays(2);
        Assert.Equal(CoinState.None, Coins.ActivityToday(data, gym, Rewards.Compute(data, wednesday), wednesday));
        data.Entries.Add(Log(gym, wednesday));
        Assert.Equal(0, Gold(wednesday));

        var next = monday.AddDays(7);
        Assert.Equal(CoinState.Possible, Coins.ActivityToday(data, gym, Rewards.Compute(data, next), next));
    }

    [Fact]
    public void Steps_give_2_gold_at_the_target_and_5_more_at_the_stretch()
    {
        var day = new DateOnly(2026, 12, 14); // after the rule came (#288)
        var steps = new Activity
        {
            Name = "Steps", Kind = ActivityKind.Quantity, Unit = "steps", Source = Activity.StepsSource, StartDate = day.AddDays(-30),
            Schedule = new Schedule { Frequency = Frequency.Daily }, Goal = ActivityTemplates.StepsGoal(),
        };
        var data = new TrackerData { Activities = [steps] };
        void Walk(double count) => data.Entries.Add(new Entry { ActivityId = steps.Id, Timestamp = day.ToDateTime(new TimeOnly(18, 0)), Value = count });
        int Gold() => Rewards.Compute(data, day).Where(r => r.Source == RewardSource.Activity).Sum(r => r.Gold);
        int Left() => Coins.ActivityGoldLeft(data, steps, Rewards.Compute(data, day), day);

        Walk(3000);
        Assert.Equal(0, Gold()); // logged, but not the usual 5
        Assert.Equal(Rewards.StepsTargetGold + Rewards.StepsStretchGold, Left());

        Walk(3500);
        Assert.Equal(Rewards.StepsTargetGold, Gold());
        Assert.Equal(Rewards.StepsStretchGold, Left());
        Assert.Equal(CoinState.Possible, Coins.ActivityToday(data, steps, Rewards.Compute(data, day), day));

        Walk(4000);
        Assert.Equal(Rewards.StepsTargetGold + Rewards.StepsStretchGold, Gold());
        Assert.Equal(0, Left());
        Assert.Equal(CoinState.Earned, Coins.ActivityToday(data, steps, Rewards.Compute(data, day), day));
    }

    [Fact]
    public void Steps_gold_before_the_rule_stays()
    {
        var steps = new Activity
        {
            Name = "Steps", Kind = ActivityKind.Quantity, Source = Activity.StepsSource, StartDate = Monday.AddDays(-30),
            Schedule = new Schedule { Frequency = Frequency.Daily }, Goal = ActivityTemplates.StepsGoal(),
        };
        var data = new TrackerData { Activities = [steps], Entries = [new Entry { ActivityId = steps.Id, Timestamp = Monday.ToDateTime(new TimeOnly(18, 0)), Value = 100 }] };

        Assert.Equal(Rewards.ActivityGold, Rewards.Compute(data, Monday).Where(r => r.Source == RewardSource.Activity).Sum(r => r.Gold));
    }

    [Fact]
    public void Gold_earned_before_the_rule_stays()
    {
        var gym = Check("Gym");
        gym.Goal = new Goal { Period = GoalPeriod.Week, Target = 1 };
        var data = new TrackerData { Activities = [gym], Entries = [Log(gym, Monday), Log(gym, Monday.AddDays(1))] };

        Assert.Equal(2 * Rewards.ActivityGold, Rewards.Compute(data, Monday.AddDays(1)).Where(r => r.Source == RewardSource.Activity).Sum(r => r.Gold));
    }

    [Fact]
    public async Task A_change_that_earns_tells_how_much_and_undoing_tells_nothing()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        var tracker = new TrackerService(EmptyStore(), time);
        await tracker.EnsureLoadedAsync();
        var told = new List<(int Xp, int Gold)>();
        tracker.Rewarded += (xp, gold) => told.Add((xp, gold));
        _ = tracker.Progress();

        var task = await tracker.AddTaskAsync("Buy milk");
        await tracker.SetTaskDoneAsync(task.Id, true);
        await tracker.SetTaskDoneAsync(task.Id, false);

        Assert.Equal([(Rewards.TodoXp + Rewards.ActiveDayXp, 0)], told);
    }
}
