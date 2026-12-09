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
        Assert.Equal(CoinState.Possible, Coins.ActivityToday(sport, Rewards.Compute(data, Monday), Monday));

        data.Entries.Add(Log(sport, Monday));
        Assert.Equal(CoinState.Earned, Coins.ActivityToday(sport, Rewards.Compute(data, Monday), Monday));
    }

    [Fact]
    public void An_activity_without_a_schedule_gives_gold_once_done_any_day()
    {
        var reading = Check("Reading");
        var data = new TrackerData { Activities = [reading] };
        Assert.Equal(CoinState.Possible, Coins.ActivityToday(reading, Rewards.Compute(data, Monday), Monday));

        data.Entries.Add(Log(reading, Monday));
        var rewards = Rewards.Compute(data, Monday);
        Assert.Equal(CoinState.Earned, Coins.ActivityToday(reading, rewards, Monday));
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
