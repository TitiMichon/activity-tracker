using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Tests;

/// <summary>XP, levels and gold (#46, #47, rules in #209), computed from the history.</summary>
public class RewardsTests
{
    private static readonly DateOnly Monday = TestData.Monday;
    private static readonly DateOnly Sunday = Monday.AddDays(6);

    private static DateTime At(DateOnly day, int hour = 10) => day.ToDateTime(new TimeOnly(hour, 0));

    private static Activity Tracker(string name) => new() { Name = name, IsTracker = true, StartDate = Monday.AddDays(-30) };

    private static Entry Log(Activity activity, DateOnly day, double? value = null) =>
        new() { ActivityId = activity.Id, Timestamp = At(day), Value = value };

    private static int Xp(TrackerData data, DateOnly today) => Rewards.Progress(data, today).TotalXp;

    private static int Gold(TrackerData data, DateOnly today) => Rewards.Progress(data, today).Gold;

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(99, 1, 99)]
    [InlineData(100, 2, 0)]
    [InlineData(299, 2, 199)]
    [InlineData(300, 3, 0)]
    [InlineData(5500, 11, 0)]
    public void Each_level_needs_100_more_XP_than_the_last(int xp, int level, int into) =>
        Assert.Equal((level, into), Rewards.LevelOf(xp));

    [Fact]
    public void Nothing_logged_earns_nothing()
    {
        var progress = Rewards.Progress(new TrackerData(), Monday);

        Assert.Equal((0, 1, 0, 100, 0), (progress.TotalXp, progress.Level, progress.LevelXp, progress.LevelNeeded, progress.Gold));
    }

    [Fact]
    public void To_dos_give_1_XP_each_up_to_10_a_day_and_no_gold()
    {
        var data = new TrackerData
        {
            Tasks = Enumerable.Range(0, 12).Select(i => new TaskItem { Title = $"Task {i}", DoneAt = At(Monday) })
                .Append(new TaskItem { Title = "Not done" }).ToList(),
        };

        Assert.Equal(10 + Rewards.ActiveDayXp, Xp(data, Monday));
        Assert.Equal(0, Gold(data, Monday));
    }

    [Fact]
    public void Trackers_give_1_XP_each_a_day_up_to_5()
    {
        var trackers = Enumerable.Range(0, 6).Select(i => Tracker($"T{i}")).ToList();
        var data = new TrackerData
        {
            Activities = trackers,
            Entries = trackers.Select(t => Log(t, Monday)).Append(Log(trackers[0], Monday)).ToList(),
        };

        Assert.Equal(5 + Rewards.ActiveDayXp, Xp(data, Monday));
    }

    [Fact]
    public void Activities_done_give_5_gold_each_and_planned_ones_50_XP_up_to_100_a_day()
    {
        var daily = Enumerable.Range(0, 4).Select(i => TestData.Check($"A{i}", Frequency.Daily)).ToList();
        var anytime = TestData.Check("Anytime");
        var data = new TrackerData
        {
            Activities = [.. daily, anytime],
            Entries = [.. daily.Select(a => Log(a, Monday)), Log(anytime, Monday)],
        };

        Assert.Equal(100 + Rewards.ActiveDayXp, Xp(data, Monday));
        Assert.Equal(5 * Rewards.ActivityGold, Gold(data, Monday)); // every one, the one without a schedule too (#240)

        // Not done: no reward. Undone (the entries removed): the reward goes too.
        data.Entries.Clear();
        Assert.Equal(0, Xp(data, Monday));
    }

    [Fact]
    public void Staying_under_a_limit_counts_as_done()
    {
        var coffee = TestData.Check("Coffee", Frequency.Daily, start: Monday);
        coffee.Goal = new Goal { Period = GoalPeriod.Day, Target = 2, Direction = GoalDirection.AtMost };
        var data = new TrackerData { Activities = [coffee], Entries = [Log(coffee, Monday)] };

        Assert.Equal(Rewards.ActivityXp + Rewards.ActiveDayXp, Xp(data, Monday));

        data.Entries.AddRange([Log(coffee, Monday), Log(coffee, Monday)]); // over the limit
        Assert.Equal(Rewards.ActiveDayXp, Xp(data, Monday));
    }

    [Fact]
    public void Tracker_streaks_give_3_7_or_10_XP_and_1_2_or_3_gold_for_every_tracker()
    {
        var water = Tracker("Water");
        var mood = Tracker("Mood");
        var steps = Tracker("Steps");
        var reading = Tracker("Reading");
        var week = Enumerable.Range(0, 7).Select(i => Monday.AddDays(i)).ToList();
        var data = new TrackerData
        {
            Activities = [water, mood, steps, reading],
            Entries =
            [
                .. week.Take(5).Select(d => Log(water, d)), // 5 in a row: 7
                .. week.Select(d => Log(mood, d)), // 7: 10
                .. week.Take(3).Select(d => Log(steps, d)), // 3: 3
                Log(reading, Monday), Log(reading, Monday.AddDays(2)), // never 3 in a row
            ],
        };

        var streaks = Rewards.Compute(data, Sunday).Where(r => r.Source == RewardSource.TrackerStreak).ToList();

        Assert.Equal([(mood.Id, 10, 3), (water.Id, 7, 2), (steps.Id, 3, 1)], streaks.Select(r => (r.ActivityId!.Value, r.Xp, r.Gold)));
    }

    [Fact]
    public void A_streak_counts_in_the_current_week_as_soon_as_it_is_reached()
    {
        var water = Tracker("Water");
        var data = new TrackerData { Activities = [water], Entries = [.. Enumerable.Range(0, 3).Select(i => Log(water, Monday.AddDays(i)))] };

        Assert.Equal(1, Gold(data, Monday.AddDays(2)));
        Assert.Equal(0, Gold(data, Monday.AddDays(1)));
    }

    [Fact]
    public void Weekly_objectives_met_give_25_gold_and_20_XP_each_once_collected()
    {
        var activities = Enumerable.Range(0, 3).Select(i =>
        {
            var a = TestData.Check($"Sport {i}");
            a.Goal = new Goal { Period = GoalPeriod.Week, Target = 2 };
            return a;
        }).ToList();
        var data = new TrackerData
        {
            Activities = activities,
            Entries = [.. activities.SelectMany(a => new[] { Log(a, Monday), Log(a, Monday.AddDays(1)) })],
        };

        Assert.Equal(3, Rewards.ToCollect(data, Sunday).Count);
        Assert.DoesNotContain(Rewards.Compute(data, Sunday), r => r.Source == RewardSource.WeeklyObjective); // not collected yet (#249)

        data.Claims.AddRange(activities.Select(a => new Claim { Id = Rewards.ClaimId(a.Id, Monday) }));
        var objectives = Rewards.Compute(data, Sunday).Where(r => r.Source == RewardSource.WeeklyObjective).ToList();
        Assert.Equal(3, objectives.Count);
        Assert.All(objectives, r => Assert.Equal((Rewards.WeeklyObjectiveGold, Rewards.WeeklyObjectiveXp), (r.Gold, r.Xp)));
        Assert.Empty(Rewards.ToCollect(data, Sunday));
        Assert.Empty(Rewards.ToCollect(new TrackerData { Activities = activities, Entries = data.Entries }, Sunday.AddDays(8))); // two weeks later: gone
        Assert.DoesNotContain(Rewards.Compute(data, Monday), r => r.Source == RewardSource.WeeklyObjective); // not met yet on Monday
    }

    [Fact]
    public void A_week_of_use_buys_a_theme()
    {
        // One daily activity done every day, one weekly objective met and two trackers logged all week.
        var music = TestData.Quantity("Music");
        music.Schedule = new Schedule { Frequency = Frequency.Daily };
        var sport = TestData.Check("Sport");
        sport.Goal = new Goal { Period = GoalPeriod.Week, Target = 3 };
        var mood = Tracker("Mood");
        var water = Tracker("Water");
        var week = Enumerable.Range(0, 7).Select(i => Monday.AddDays(i)).ToList();
        var data = new TrackerData
        {
            Activities = [music, sport, mood, water],
            Entries = [.. week.SelectMany(d => new[] { Log(music, d, 30), Log(mood, d), Log(water, d) }), .. week.Take(3).Select(d => Log(sport, d))],
        };

        data.Claims.Add(new Claim { Id = Rewards.ClaimId(sport.Id, Monday) }); // its objective collected (#249)
        Assert.True(Gold(data, Sunday) >= 70, $"{Gold(data, Sunday)} gold");
    }
}
