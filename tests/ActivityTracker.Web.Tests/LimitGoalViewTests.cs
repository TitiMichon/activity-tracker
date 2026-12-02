using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>"At most" goals (#36) in the editor, objectives, trackers and heatmap.</summary>
public class LimitGoalViewTests : WebTestBase
{
    private Activity Cigarettes(double limit = 5, bool tracker = false, int startDaysAgo = 10)
    {
        var a = Check("Cigarettes");
        a.StartDate = Today.AddDays(-startDaysAgo);
        a.IsTracker = tracker;
        a.Goal = new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Count, Target = limit, Direction = GoalDirection.AtMost };
        return Add(a);
    }

    private void Log(Activity a, DateOnly date, int times)
    {
        for (var i = 0; i < times; i++)
        {
            Sync(Tracker.LogAsync(a.Id, at: date.ToDateTime(new TimeOnly(8 + i, 0))));
        }
    }

    [Fact]
    public void Creating_an_at_most_goal_in_the_editor()
    {
        var cut = Render<ActivityEditorPage>();

        cut.Find("[data-testid=activity-name]").Input("Coffee");
        cut.Find("[data-testid=activity-has-goal]").Change(true);
        Assert.Equal(nameof(GoalDirection.AtLeast), cut.Find("[data-testid=goal-direction]").GetAttribute("value"));
        cut.Find("[data-testid=goal-direction]").Change(nameof(GoalDirection.AtMost));
        Assert.Equal("Limit", cut.Find("[data-testid=goal-target]").GetAttribute("aria-label"));
        cut.Find("[data-testid=goal-target]").Change("2");
        cut.Find("[data-testid=activity-form]").Submit();

        var goal = Assert.Single(Tracker.Activities).Goal!;
        Assert.Equal(GoalDirection.AtMost, goal.Direction);
        Assert.Equal(2, goal.Target);
    }

    [Fact]
    public void A_limit_of_zero_can_be_saved()
    {
        var cut = Render<ActivityEditorPage>();

        cut.Find("[data-testid=activity-name]").Input("Cigarettes");
        cut.Find("[data-testid=activity-has-goal]").Change(true);
        cut.Find("[data-testid=goal-direction]").Change(nameof(GoalDirection.AtMost));
        cut.Find("[data-testid=goal-target]").Change("0");
        cut.Find("[data-testid=activity-form]").Submit();

        Assert.Equal(0, Assert.Single(Tracker.Activities).Goal!.Target);
    }

    [Fact]
    public void Editing_keeps_the_direction()
    {
        var a = Cigarettes();
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, a.Id));

        Assert.Equal(nameof(GoalDirection.AtMost), cut.Find("[data-testid=goal-direction]").GetAttribute("value"));
        cut.Find("[data-testid=goal-direction]").Change(nameof(GoalDirection.AtLeast));
        cut.Find("[data-testid=activity-form]").Submit();

        Assert.Equal(GoalDirection.AtLeast, Tracker.GetActivity(a.Id)!.Goal!.Direction);
    }

    [Fact]
    public void Objective_within_the_limit_shows_what_is_still_allowed()
    {
        var a = Cigarettes(5);
        Log(a, Today, 3);

        var cut = Render<GoalProgressBar>(p => p
            .Add(x => x.Activity, a)
            .Add(x => x.Progress, GoalCalculator.Progress(a, Tracker.Entries, Today, DayOfWeek.Monday))
            .Add(x => x.Today, Today));

        var goal = cut.Find("[data-testid=goal]");
        Assert.DoesNotContain("over", goal.ClassName);
        Assert.Contains("3 / 5 times", goal.TextContent);
        Assert.DoesNotContain("✅", cut.Find(".goal-numbers").TextContent);
        Assert.Contains("at most 5× per day", goal.TextContent);
        Assert.Contains("2 more allowed · last day", goal.TextContent);
    }

    [Fact]
    public void Objective_over_the_limit_is_a_warning()
    {
        var a = Cigarettes(5);
        Log(a, Today, 7);

        var cut = Render<GoalProgressBar>(p => p
            .Add(x => x.Activity, a)
            .Add(x => x.Progress, GoalCalculator.Progress(a, Tracker.Entries, Today, DayOfWeek.Monday))
            .Add(x => x.Today, Today));

        var goal = cut.Find("[data-testid=goal]");
        Assert.Contains("over", goal.ClassName);
        Assert.Contains("⚠️", cut.Find(".goal-numbers").TextContent);
        Assert.Contains("over the limit by 2", goal.TextContent);
        Assert.Equal("100", cut.Find("[role=progressbar]").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Objective_reached_once_the_period_ended_within_the_limit()
    {
        var a = Cigarettes(5);
        Log(a, Today.AddDays(-1), 2);

        var cut = Render<GoalProgressBar>(p => p
            .Add(x => x.Activity, a)
            .Add(x => x.Progress, GoalCalculator.Progress(a, Tracker.Entries, Today.AddDays(-1), DayOfWeek.Monday))
            .Add(x => x.Today, Today));

        Assert.Contains("✅", cut.Find(".goal-numbers").TextContent);
        Assert.Contains("objective reached", cut.Find("[data-testid=goal]").TextContent);
    }

    [Fact]
    public void Tracker_turns_red_over_its_daily_limit()
    {
        // A check tracker is done or not (one entry a day): counting toward a limit is a quantity tracker.
        Add(new Activity { Name = "Cigarettes", Kind = ActivityKind.Quantity, StartDate = Today, IsTracker = true, DailyLimit = 1 });
        var cut = Render<TrackerRow>();

        cut.Find(".tracker-circle").Click();
        Assert.Equal("Cigarettes: 1 of at most 1", cut.Find(".tracker-circle").GetAttribute("aria-label"));
        Assert.DoesNotContain("over", cut.Find(".tracker-circle").ClassName);

        cut.Find(".tracker-circle").Click();
        Assert.Contains("over", cut.Find(".tracker-circle").ClassName);
        Assert.Equal("Cigarettes: 2, over the limit of 1", cut.Find(".tracker-circle").GetAttribute("aria-label"));
    }

    [Fact]
    public void Heatmap_reads_days_within_the_limit_as_success()
    {
        var a = Cigarettes(4, startDaysAgo: 3);
        Log(a, Today.AddDays(-2), 6);
        Log(a, Today.AddDays(-1), 1);

        var cut = Render<HeatmapPanel>(p => p
            .Add(x => x.Activity, a)
            .Add(x => x.From, Today.AddDays(-4))
            .Add(x => x.To, Today));

        var cells = cut.FindAll(".hm-cell[data-level]");
        Assert.Equal("0", cells[0].GetAttribute("data-level")); // before the start date
        Assert.Equal("4", cells[1].GetAttribute("data-level")); // nothing logged: best day
        Assert.Contains("over", cells[2].ClassName);
        Assert.Contains("over the limit", cells[2].GetAttribute("title"));
        Assert.Equal("3", cells[3].GetAttribute("data-level"));
        Assert.Contains("within the limit", cells[3].GetAttribute("title"));
        Assert.Equal("3", cut.Find("[data-testid=stat-within-limit]").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=stat-over-limit]").TextContent);
        Assert.Contains("Over the limit", cut.Find(".heatmap-legend").TextContent);

        // The streaks are in the stats card under the heatmap (#119).
        var card = Render<ActivityStatsCard>(p => p.Add(x => x.Activity, a));
        Assert.Equal("1", card.Find("[data-testid=stat-current-streak]").TextContent);
        Assert.Equal("1", card.Find("[data-testid=stat-best-streak]").TextContent);
    }
}
