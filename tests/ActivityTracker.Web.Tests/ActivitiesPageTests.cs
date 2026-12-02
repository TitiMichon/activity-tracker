using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Activities tab (#119): a list, the week (the default) and the stats, like the Track tab.</summary>
public class ActivitiesPageTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private Activity Daily(string name, string icon = "🏃", string color = "#22c55e")
    {
        var a = Check(name, Frequency.Daily);
        a.Icon = icon;
        a.Color = color;
        return Add(a);
    }

    [Fact]
    public void It_opens_on_the_week_between_the_list_and_the_stats_and_swipes_like_track()
    {
        Daily("Run");
        Nav.NavigateTo("activities");
        var cut = Render<ActivitiesPage>();

        Assert.Equal(["list", "week", "stats"], cut.FindAll(".track-views button").Select(b => b.GetAttribute("data-testid")!["activities-view-".Length..]));
        Assert.Equal("true", cut.Find("[data-testid=activities-view-week]").GetAttribute("aria-pressed"));
        Assert.NotNull(cut.Find("[data-testid=activity-week]"));
        Assert.Single(JSInterop.Invocations, i => i.Identifier == "tracker.trackSwipe");

        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(-1)); // finger to the right: the list
        Assert.Equal(Nav.BaseUri + "activities?view=list", Nav.Uri);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=activity-blocks]")));
        Assert.Contains("from-left", cut.Find("[data-testid=activities-view]").ClassName);
        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(-1)); // nothing before the list
        Assert.Equal(Nav.BaseUri + "activities?view=list", Nav.Uri);

        cut.Find("[data-testid=activities-view-stats]").Click();
        Assert.Equal(Nav.BaseUri + "activities?view=stats", Nav.Uri);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=activity-stats]")));
    }

    [Fact]
    public void The_week_has_a_row_per_active_activity_and_a_square_per_day()
    {
        var run = Daily("Run", color: "#ff0000");
        Daily("Read", "📖");
        var old = Daily("Old");
        Sync(Tracker.SetArchivedAsync(old.Id, true));
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);
        Sync(Tracker.LogAsync(run.Id, at: Today.AddDays(1).ToDateTime(new TimeOnly(9, 0)))); // Tuesday
        Time.Advance(TimeSpan.FromDays(2)); // Wednesday 18 Nov

        var cut = Render<ActivityWeekView>();

        Assert.Equal(["Run", "Read"], cut.FindAll("[data-testid=activity-week-row] .tw-label").Select(l => l.TextContent));
        var squares = cut.FindAll("[data-testid=activity-week-row]")[0].QuerySelectorAll("[data-testid=activity-week-day]");
        Assert.Equal(7, squares.Length);
        Assert.Equal(["Missed", "Done", "Planned", "Planned"], squares.Take(4).Select(s => s.GetAttribute("data-state")));
        Assert.Contains("full", squares[1].ClassName);
        Assert.Contains("--c:#ff0000", squares[1].GetAttribute("style"));
        Assert.Contains("missed", squares[0].ClassName);
        Assert.Contains("planned", squares[3].ClassName);
        Assert.Equal("Run, Tue 17 Nov: done", squares[1].GetAttribute("aria-label"));

        // The arrows go back, and ahead to what is planned.
        cut.Find("[data-testid=activity-week-next]").Click();
        Assert.Equal("23 – 29 Nov", cut.Find("[data-testid=activity-week-range]").TextContent);
        Assert.All(cut.FindAll("[data-testid=activity-week-day]"), s => Assert.Equal("Planned", s.GetAttribute("data-state")));
        cut.Find("[data-testid=activity-week-prev]").Click();
        cut.Find("[data-testid=activity-week-prev]").Click();
        Assert.Equal("9 – 15 Nov", cut.Find("[data-testid=activity-week-range]").TextContent);
    }

    [Fact]
    public void Without_activities_the_week_offers_to_add_one()
    {
        var cut = Render<ActivityWeekView>();

        Assert.Equal("activities/new", cut.Find("[data-testid=activity-week-add]").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=activity-week]"));
    }

    [Fact]
    public void The_list_has_blocks_then_add_then_the_archived_ones_faded_without_templates()
    {
        var run = Daily("Run");
        var read = Daily("Read", "📖", "#0ea5e9");
        var old = Daily("Old");
        Sync(Tracker.SetArchivedAsync(old.Id, true));
        Sync(Tracker.LogAsync(run.Id));
        Nav.NavigateTo("activities?view=list");

        var cut = Render<ActivitiesPage>();

        Assert.Empty(cut.FindAll("p"));
        Assert.Empty(cut.FindAll("[data-testid^=template-]"));
        var blocks = cut.FindAll("[data-testid=activity-block]");
        Assert.Equal(["Run", "Read"], blocks.Select(b => b.QuerySelector(".tb-name")!.TextContent));
        Assert.Equal("📖", blocks[1].QuerySelector(".tb-icon")!.TextContent);
        Assert.Contains("--c:#0ea5e9", blocks[1].GetAttribute("style"));
        Assert.NotNull(blocks[0].QuerySelector("[data-testid=activity-block-done]"));
        Assert.Equal("Today", blocks[1].QuerySelector("[data-testid=activity-block-next]")!.TextContent);
        Assert.Equal($"activities/{read.Id}?from=list", blocks[1].QuerySelector("[data-testid=activity-block-link]")!.GetAttribute("href"));
        Assert.Equal("activities/new", cut.Find("[data-testid=activity-block-add]").GetAttribute("href"));

        var archived = Assert.Single(cut.FindAll("[data-testid=activity-block-archived]"));
        Assert.Contains("inactive", archived.ClassName);
        Assert.Equal("Old, archived", archived.GetAttribute("aria-label"));
        Assert.Empty(archived.QuerySelectorAll(".tb-grip"));
        // In that order: the blocks, "Add", the archived ones.
        var order = cut.Find("[data-testid=activity-blocks]").QuerySelectorAll("[data-testid^=activity-block]").Select(e => e.GetAttribute("data-testid")).ToList();
        Assert.True(order.IndexOf("activity-block-add") < order.IndexOf("activity-block-archived"));
    }

    [Fact]
    public void A_long_press_on_a_block_opens_its_editor()
    {
        var run = Daily("Run");
        var cut = Render<ActivityBlocks>();

        cut.Find("[data-testid=activity-block]").ContextMenu();

        Assert.Equal(Nav.BaseUri + $"activities/{run.Id}?from=list", Nav.Uri);
    }

    [Fact]
    public void Blocks_are_dragged_or_moved_with_the_keys_and_the_order_is_used_everywhere()
    {
        Daily("A");
        Daily("B");
        var c = Daily("C");
        var cut = Render<ActivityBlocks>();
        var call = Assert.Single(JSInterop.Invocations, i => i.Identifier == "tracker.trackSort");
        Assert.Equal(2, call.Arguments.Count);
        Assert.Equal(c.Id.ToString(), cut.FindAll("[data-testid=activity-block]")[2].GetAttribute("data-sort-id"));

        // A drop (from app.js) moves C to the top.
        cut.InvokeAsync(() => cut.Instance.Move(c.Id.ToString(), 0));
        cut.WaitForAssertion(() => Assert.Equal(["C", "A", "B"], cut.FindAll("[data-testid=activity-block] .tb-name").Select(n => n.TextContent)));
        Assert.Equal(["C", "A", "B"], Render<ActivityWeekView>().FindAll(".tw-label").Select(l => l.TextContent));

        cut.FindAll("[data-testid=activity-block-grip]")[0].KeyDown("ArrowDown");
        cut.WaitForAssertion(() => Assert.Equal(["A", "C", "B"], Tracker.Activities.Select(a => a.Name)));
        cut.FindAll("[data-testid=activity-block-grip]")[0].KeyDown("ArrowUp"); // already first
        Assert.Equal(["A", "C", "B"], Tracker.Activities.Select(a => a.Name));
    }

    [Fact]
    public void A_drag_moves_a_block_within_its_group()
    {
        var health = Sync(Tracker.AddGroupAsync("Health"));
        var run = Daily("Run");
        run.GroupId = health.Id;
        Sync(Tracker.SaveActivityAsync(run));
        Daily("Cook");
        var swim = Daily("Swim");
        swim.GroupId = health.Id;
        Sync(Tracker.SaveActivityAsync(swim));
        var cut = Render<ActivityBlocks>();

        Assert.Equal(["Run", "Swim"], cut.FindAll("[data-testid=activity-section]")[0].QuerySelectorAll(".tb-name").Select(n => n.TextContent));
        cut.InvokeAsync(() => cut.Instance.Move(swim.Id.ToString(), 0));

        cut.WaitForAssertion(() => Assert.Equal(["Swim", "Run"], cut.FindAll("[data-testid=activity-section]")[0].QuerySelectorAll(".tb-name").Select(n => n.TextContent)));
        Assert.Equal(["Swim", "Cook", "Run"], Tracker.Activities.Select(a => a.Name)); // Cook keeps its place
    }

    [Fact]
    public void The_stats_show_the_first_activity_its_heatmap_and_its_stats_card()
    {
        var run = Daily("Run");
        run.Goal = new Goal { Target = 3, Period = GoalPeriod.Week };
        Sync(Tracker.SaveActivityAsync(run));
        var read = Daily("Read", "📖");
        Sync(Tracker.LogAsync(run.Id, at: Today.AddDays(-1).ToDateTime(new TimeOnly(9, 0))));
        Sync(Tracker.LogAsync(run.Id, at: Today.ToDateTime(new TimeOnly(9, 0))));
        Nav.NavigateTo("activities?view=stats");

        var cut = Render<ActivitiesPage>();

        Assert.Equal(["Run", "Read"], cut.FindAll("[data-testid=activity-chip]").Select(c => c.GetAttribute("aria-label")));
        Assert.Equal("true", cut.FindAll("[data-testid=activity-chip]")[0].GetAttribute("aria-pressed"));
        Assert.Equal("Run", cut.Find("[data-testid=heatmap-panel] h2").TextContent);
        Assert.Contains("1", cut.Find("[data-testid=activity-stats-week]").TextContent); // the week starts today
        Assert.Contains("2", cut.Find("[data-testid=activity-stats-month]").TextContent);
        Assert.Contains("2", cut.Find("[data-testid=activity-stats-lifetime]").TextContent);
        Assert.Equal("2", cut.Find("[data-testid=stat-current-streak]").TextContent);
        Assert.Equal("2", cut.Find("[data-testid=stat-best-streak]").TextContent);
        Assert.Contains("1 / 3", cut.Find("[data-testid=activity-stats] [data-testid=goal]").TextContent);

        cut.FindAll("[data-testid=activity-chip]")[1].Click();
        Assert.Contains($"activity={read.Id}", Nav.Uri);
        cut.WaitForAssertion(() => Assert.Equal("Read", cut.Find("[data-testid=heatmap-panel] h2").TextContent));
        Assert.Empty(cut.FindAll("[data-testid=goal]"));

        // "All": no stats card of an activity.
        cut.Find("[data-testid=all-chip]").Click();
        cut.WaitForAssertion(() => Assert.Equal("All activities", cut.Find("[data-testid=heatmap-panel] h2").TextContent));
        Assert.Empty(cut.FindAll("[data-testid=activity-stats]"));
    }

    [Fact]
    public void The_heatmap_options_are_behind_the_settings_icon()
    {
        Daily("Run");
        Daily("Read");
        Nav.NavigateTo("activities?view=stats");
        var cut = Render<ActivitiesPage>();
        Assert.Empty(cut.FindAll("[data-testid=heatmap-options]"));

        cut.Find("[data-testid=heatmap-settings]").Click();
        Assert.Equal("true", cut.Find("[data-testid=heatmap-settings]").GetAttribute("aria-expanded"));
        cut.Find("[data-testid=heatmap-separate]").Change(true);

        Assert.Contains("separate=1", Nav.Uri);
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-testid=heatmap-panel]").Count));
        Assert.Empty(cut.FindAll("[data-testid=activity-chip]"));
    }

    [Fact]
    public void The_editor_opened_from_the_list_goes_back_to_it()
    {
        var run = Daily("Run");

        Nav.NavigateTo($"activities/{run.Id}?from=list");
        Render<ActivityEditorPage>(p => p.Add(x => x.Id, run.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri + "activities?view=list", Nav.Uri);

        Nav.NavigateTo($"activities/{run.Id}");
        Render<ActivityEditorPage>(p => p.Add(x => x.Id, run.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri + "activities", Nav.Uri);
    }
}
