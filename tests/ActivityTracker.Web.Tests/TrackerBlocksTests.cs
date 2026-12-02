using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Track tab's blocks (#98).</summary>
public class TrackerBlocksTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private Activity AddTracker(Activity activity)
    {
        activity.IsTracker = true;
        activity.StartDate = Today.AddDays(-30);
        return Add(activity);
    }

    private Activity Water(double? goal = null, double? limit = null) => AddTracker(new Activity
    {
        Name = "Water", Icon = "💧", Color = "#0ea5e9", Kind = ActivityKind.Quantity, Unit = "glasses", DefaultValue = 1,
        DailyGoal = goal, DailyLimit = limit,
    });

    [Fact]
    public void A_block_shows_the_icon_name_and_value_and_steps_with_plus_and_minus()
    {
        Water(goal: 2);
        var cut = Render<TrackerBlocks>();

        var block = cut.Find("[data-testid=tracker-block]");
        Assert.Equal("💧", block.QuerySelector(".tb-icon")!.TextContent);
        Assert.Equal("Water", block.QuerySelector(".tb-name")!.TextContent);
        Assert.Contains("--c:#0ea5e9", block.GetAttribute("style"));
        Assert.True(cut.Find("[data-testid=tracker-block-minus]").HasAttribute("disabled"));

        cut.Find("[data-testid=tracker-block-plus]").Click();
        cut.Find("[data-testid=tracker-block-plus]").Click();
        cut.Find("[data-testid=tracker-block-plus]").Click();
        cut.Find("[data-testid=tracker-block-minus]").Click();

        Assert.Equal("2/2", cut.Find("[data-testid=tracker-block-value]").TextContent.Trim());
        Assert.Equal("Water: 2 of 2, goal met", cut.Find("[data-testid=tracker-block-value]").GetAttribute("aria-label"));
        Assert.NotNull(cut.Find("[data-testid=tracker-block-met]"));
        Assert.Equal(2, Tracker.EntriesOn(Today).Count());
    }

    [Fact]
    public void A_check_tracker_has_a_check_button()
    {
        AddTracker(Check("Vitamins"));
        var cut = Render<TrackerBlocks>();
        Assert.Empty(cut.FindAll("[data-testid=tracker-block-plus]"));

        cut.Find("[data-testid=tracker-block-check]").Click();
        Assert.Equal("true", cut.Find("[data-testid=tracker-block-check]").GetAttribute("aria-pressed"));
        Assert.Single(Tracker.EntriesOn(Today));
        Assert.Empty(cut.Find("[data-testid=tracker-block-value]").TextContent.Trim()); // the button says it all

        cut.Find("[data-testid=tracker-block-check]").Click(); // a check toggles, like on Today (#97)
        Assert.Equal("false", cut.Find("[data-testid=tracker-block-check]").GetAttribute("aria-pressed"));
        Assert.Empty(Tracker.EntriesOn(Today));
    }

    [Fact]
    public void The_check_shows_once_the_objective_of_the_week_is_met()
    {
        var run = Check("Run");
        run.Goal = new Goal { Period = GoalPeriod.Week, Target = 2 };
        AddTracker(run);
        Sync(Tracker.LogAsync(run.Id, at: Today.AddDays(-1).ToDateTime(new TimeOnly(8, 0)))); // Sunday: last week
        Sync(Tracker.LogAsync(run.Id));
        var cut = Render<TrackerBlocks>();
        Assert.Empty(cut.FindAll("[data-testid=tracker-block-met]"));

        Sync(Tracker.LogAsync(run.Id));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tracker-block-met]")));
    }

    [Fact]
    public void A_scale_block_takes_the_color_of_the_level_unless_it_keeps_its_own()
    {
        var mood = AddTracker(ActivityTemplates.Create("mood", Today));
        var cut = Render<TrackerBlocks>();

        cut.Find("[data-testid=tracker-block-right]").Click();
        Assert.Contains($"--c:{mood.Options[0].Color}", cut.Find("[data-testid=tracker-block]").GetAttribute("style"));

        mood.UseScaleColors = false;
        Sync(Tracker.SaveActivityAsync(mood));
        cut.WaitForAssertion(() => Assert.Contains($"--c:{mood.Color}", cut.Find("[data-testid=tracker-block]").GetAttribute("style")));
    }

    [Fact]
    public void Over_the_limit_the_block_turns_red()
    {
        Water(limit: 1);
        var cut = Render<TrackerBlocks>();

        cut.Find("[data-testid=tracker-block-plus]").Click();
        Assert.DoesNotContain("over", cut.Find("[data-testid=tracker-block]").ClassName);
        cut.Find("[data-testid=tracker-block-plus]").Click();
        Assert.Contains("over", cut.Find("[data-testid=tracker-block]").ClassName);
    }

    [Fact]
    public void A_long_press_opens_the_editor()
    {
        var water = Water();
        var cut = Render<TrackerBlocks>();

        cut.Find("[data-testid=tracker-block]").ContextMenu();

        Assert.Equal(Nav.BaseUri + $"track/{water.Id}?from=blocks", Nav.Uri);
    }

    [Fact]
    public void Active_blocks_then_add_then_the_inactive_ones_faded()
    {
        var old = AddTracker(Check("Old"));
        Sync(Tracker.SetTrackerActiveAsync(old.Id, false));
        Water();
        var cut = Render<TrackerBlocks>();

        var blocks = cut.FindAll(".tracker-blocks > .tb").Select(b => b.GetAttribute("data-testid")).ToList();
        Assert.Equal(["tracker-block", "tracker-block-add", "tracker-block-inactive"], blocks);
        Assert.Equal($"track/{old.Id}?from=blocks", cut.Find("[data-testid=tracker-block-inactive]").GetAttribute("href"));
        Assert.Empty(cut.Find("[data-testid=tracker-block-inactive]").QuerySelectorAll("button"));
    }

    [Fact]
    public void A_scale_block_changes_its_level_with_the_left_and_right_arrows()
    {
        var mood = AddTracker(ActivityTemplates.Create("mood", Today));
        var cut = Render<TrackerBlocks>();
        Assert.Empty(cut.FindAll("[data-testid=tracker-block-plus]"));
        Assert.True(cut.Find("[data-testid=tracker-block-left]").HasAttribute("disabled"));

        cut.Find("[data-testid=tracker-block-right]").Click();
        cut.Find("[data-testid=tracker-block-right]").Click();
        Assert.Equal("Mood: level 2", cut.Find("[data-testid=tracker-block-value]").GetAttribute("aria-label"));
        cut.Find("[data-testid=tracker-block-left]").Click();
        Assert.Equal("Mood: level 1", cut.Find("[data-testid=tracker-block-value]").GetAttribute("aria-label"));

        for (var i = 1; i < mood.Options.Count; i++)
        {
            cut.Find("[data-testid=tracker-block-right]").Click();
        }

        Assert.True(cut.Find("[data-testid=tracker-block-right]").HasAttribute("disabled")); // the last level
        Assert.Single(Tracker.EntriesOn(Today)); // one level a day
    }

    [Fact]
    public async Task Each_active_block_has_a_grip_to_reorder_it_and_the_order_shows_on_today()
    {
        Water();
        AddTracker(Check("Vitamins"));
        var old = AddTracker(Check("Old"));
        Sync(Tracker.SetTrackerActiveAsync(old.Id, false));
        var cut = Render<TrackerBlocks>();
        Assert.Equal(2, cut.FindAll("[data-testid=tracker-block-grip]").Count);
        Assert.Equal("Move Water", cut.Find("[data-testid=tracker-block-grip]").GetAttribute("aria-label"));
        Assert.Empty(cut.Find("[data-testid=tracker-block-inactive]").QuerySelectorAll(".tb-grip"));

        // A drop (from app.js) moves the first block to the second place.
        await cut.InvokeAsync(() => cut.Instance.Move(Tracker.Trackers()[0].Id.ToString(), 1));

        cut.WaitForAssertion(() => Assert.Equal(["Vitamins", "Water"], cut.FindAll("[data-testid=tracker-block] .tb-name").Select(n => n.TextContent)));
        Assert.Equal(["Vitamins", "Water"], Render<TrackerRow>().FindAll("[data-testid=tracker]").Select(t => t.TextContent.Contains("Water") ? "Water" : "Vitamins"));
    }

    [Fact]
    public void The_arrow_keys_on_a_grip_move_its_block()
    {
        Water();
        AddTracker(Check("Vitamins"));
        var cut = Render<TrackerBlocks>();

        cut.FindAll("[data-testid=tracker-block-grip]")[1].KeyDown("ArrowUp");
        cut.WaitForAssertion(() => Assert.Equal(["Vitamins", "Water"], Tracker.Trackers().Select(t => t.Name)));

        cut.FindAll("[data-testid=tracker-block-grip]")[0].KeyDown("ArrowUp"); // already first
        cut.FindAll("[data-testid=tracker-block-grip]")[0].KeyDown("ArrowDown");
        cut.WaitForAssertion(() => Assert.Equal(["Water", "Vitamins"], Tracker.Trackers().Select(t => t.Name)));
    }

    [Fact]
    public void The_drag_and_drop_is_set_up_on_the_list()
    {
        Water();
        var cut = Render<TrackerBlocks>();

        var call = Assert.Single(JSInterop.Invocations, i => i.Identifier == "tracker.trackSort");
        Assert.Equal(2, call.Arguments.Count);
    }
}
