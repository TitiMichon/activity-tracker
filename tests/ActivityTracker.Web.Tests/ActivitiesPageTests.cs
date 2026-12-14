using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Activities tab (#124): the v1.6.0 list (the default) without groups, then the stats.</summary>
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
    public void It_opens_on_the_list_and_swipes_to_the_trackers_then_the_stats()
    {
        Daily("Run");
        Nav.NavigateTo("activities");
        var cut = Render<ActivitiesPage>();

        Assert.Equal(["list", "trackers", "stats"], cut.FindAll(".track-views button").Select(b => b.GetAttribute("data-testid")!["activities-view-".Length..]));
        Assert.Equal("true", cut.Find("[data-testid=activities-view-list]").GetAttribute("aria-pressed"));
        Assert.NotNull(cut.Find("[data-testid=activity-list]"));
        Assert.Single(JSInterop.Invocations, i => i.Identifier == "tracker.trackSwipe");

        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(-1)); // nothing before the list
        Assert.Equal(Nav.BaseUri + "activities", Nav.Uri);

        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(1));
        Assert.Equal(Nav.BaseUri + "activities?view=trackers", Nav.Uri);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tracker-blocks]")));
        var html = cut.Find("[data-testid=activities-view]").InnerHtml; // the week, then the blocks and their + (#344)
        Assert.InRange(html.IndexOf("data-testid=\"tracker-week\"", StringComparison.Ordinal), 0, html.IndexOf("data-testid=\"tracker-blocks\"", StringComparison.Ordinal) - 1);
        Assert.Contains("from-right", cut.Find("[data-testid=activities-view]").ClassName);

        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(1));
        Assert.Equal(Nav.BaseUri + "activities?view=stats", Nav.Uri);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=insights]")));
        cut.InvokeAsync(() => cut.FindComponent<ViewSwitch>().Instance.Swipe(1)); // nothing after the stats
        Assert.Equal(Nav.BaseUri + "activities?view=stats", Nav.Uri);

        cut.Find("[data-testid=activities-view-list]").Click();
        Assert.Equal(Nav.BaseUri + "activities", Nav.Uri);
    }

    [Theory]
    [InlineData("activities?view=week")]
    [InlineData("activities?view=list")]
    public void Old_views_of_v1_7_open_the_list(string link)
    {
        Daily("Run");
        Nav.NavigateTo(link);

        var cut = Render<ActivitiesPage>();

        Assert.NotNull(cut.Find("[data-testid=activity-list]"));
        Assert.Empty(cut.FindAll("[data-testid=activity-week]"));
    }

    [Fact]
    public void Each_row_says_when_the_next_session_is_and_how_far_the_objective_is()
    {
        var piano = Check("Piano", Frequency.Weekly);
        piano.Schedule.DaysOfWeek = [DayOfWeek.Thursday]; // today is a Monday
        piano.Goal = new Goal { Target = 4, Period = GoalPeriod.Week };
        Add(piano);
        Sync(Tracker.LogAsync(piano.Id));
        var cigarettes = Check("Cigarettes", Frequency.Daily);
        cigarettes.Goal = new Goal { Target = 0, Period = GoalPeriod.Day, Direction = GoalDirection.AtMost };
        Add(cigarettes);
        Sync(Tracker.LogAsync(cigarettes.Id));

        var rows = Render<ActivitiesPage>().FindAll("[data-testid=activity-row]");

        Assert.Equal("Thursday", rows[0].QuerySelector("[data-testid=activity-next]")!.TextContent);
        Assert.Equal("25", rows[0].QuerySelector("[role=progressbar]")!.GetAttribute("aria-valuenow"));
        Assert.Equal("1 / 4", rows[0].QuerySelector(".activity-goal-numbers")!.TextContent);
        Assert.Equal("Tomorrow", rows[1].QuerySelector("[data-testid=activity-next]")!.TextContent); // done today
        Assert.Contains("over", rows[1].QuerySelector("[data-testid=activity-goal]")!.ClassName);
    }

    [Fact]
    public void The_list_has_its_rows_then_the_add_block_then_the_archived_ones()
    {
        var run = Daily("Run");
        run.Goal = new Goal { Target = 3, Period = GoalPeriod.Week };
        Sync(Tracker.SaveActivityAsync(run));
        Daily("Read", "📖", "#0ea5e9");
        var old = Daily("Old");
        Sync(Tracker.SetArchivedAsync(old.Id, true));
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);
        Nav.NavigateTo("activities");

        var cut = Render<ActivitiesPage>();

        var rows = cut.FindAll("[data-testid=activity-row]");
        Assert.Equal(["Run", "Read"], rows.Select(r => r.QuerySelector("strong")!.TextContent));
        Assert.Equal("Today", rows[0].QuerySelector("[data-testid=activity-next]")!.TextContent); // #157
        Assert.Equal("0 / 3", rows[0].QuerySelector(".activity-goal-numbers")!.TextContent);
        Assert.Null(rows[1].QuerySelector("[data-testid=activity-goal]")); // no objective, no bar
        Assert.Equal($"activities/{run.Id}", rows[0].QuerySelector("a")!.GetAttribute("href"));
        Assert.NotNull(rows[0].QuerySelector("[data-testid=activity-grip]"));

        // No group headers, no group manager, no button at the top (#124).
        Assert.Empty(cut.FindAll("[data-testid=group-head]"));
        Assert.Empty(cut.FindAll("[data-testid=group-manager]"));
        Assert.Empty(cut.FindAll(".page-head a"));

        Assert.Equal("activities/new", cut.Find("[data-testid=activity-add] [data-testid=activity-new]").GetAttribute("href"));
        Assert.NotNull(cut.Find("[data-testid=activity-add] [data-testid=template-sport]"));
        Assert.Empty(cut.FindAll("[data-testid=template-mood]")); // a tracker's
        Assert.Equal("track/new?from=activities", cut.Find("[data-testid=activity-add] [data-testid=tracker-new]").GetAttribute("href")); // #339

        var archived = Assert.Single(cut.FindAll("[data-testid=activity-row-archived]"));
        Assert.Contains("archived", archived.ClassName);
        Assert.Empty(archived.QuerySelectorAll("[data-testid=activity-grip]"));

        // In that order: the rows, the add block, the archived ones.
        var order = cut.FindAll("[data-testid=activity-row], [data-testid=activity-add], [data-testid=activity-row-archived]")
            .Select(e => e.GetAttribute("data-testid")).ToList();
        Assert.Equal(["activity-row", "activity-row", "activity-add", "activity-row-archived"], order);
    }

    [Fact]
    public void Without_activities_only_the_add_block_shows()
    {
        var cut = Render<ActivityList>();

        Assert.Empty(cut.FindAll("[data-testid=activity-list]"));
        Assert.NotNull(cut.Find("[data-testid=activity-add]"));
    }

    [Fact]
    public void A_template_creates_the_activity_and_opens_it()
    {
        var cut = Render<ActivityList>();

        cut.Find("[data-testid=template-sport]").Click();

        var sport = Assert.Single(Tracker.Activities);
        Assert.Equal("Sport", sport.Name);
        Assert.False(sport.IsTracker);
        Assert.EndsWith($"/activities/{sport.Id}", Nav.Uri);
    }

    [Fact]
    public void Rows_are_dragged_or_moved_with_the_keys()
    {
        Daily("A");
        Daily("B");
        var c = Daily("C");
        var cut = Render<ActivityList>();
        var call = Assert.Single(JSInterop.Invocations, i => i.Identifier == "tracker.trackSort");
        Assert.Equal(2, call.Arguments.Count);
        Assert.Equal(c.Id.ToString(), cut.FindAll("[data-testid=activity-row]")[2].GetAttribute("data-sort-id"));

        // A drop (from app.js) moves C to the top.
        cut.InvokeAsync(() => cut.Instance.Move(c.Id.ToString(), 0));
        cut.WaitForAssertion(() => Assert.Equal(["C", "A", "B"], cut.FindAll("[data-testid=activity-row] strong").Select(n => n.TextContent)));

        cut.FindAll("[data-testid=activity-grip]")[0].KeyDown("ArrowDown");
        cut.WaitForAssertion(() => Assert.Equal(["A", "C", "B"], Tracker.Activities.Select(x => x.Name)));
        cut.FindAll("[data-testid=activity-grip]")[0].KeyDown("ArrowUp"); // already first
        Assert.Equal(["A", "C", "B"], Tracker.Activities.Select(x => x.Name));
    }

    [Fact]
    public void The_second_panel_switches_between_heatmap_stats_and_objectives()
    {
        var run = Daily("Run");
        run.Goal = new Goal { Target = 3, Period = GoalPeriod.Week };
        Sync(Tracker.SaveActivityAsync(run));
        Daily("Read", "📖");
        Nav.NavigateTo("activities?view=stats");

        var cut = Render<ActivitiesPage>();

        Assert.Equal(["Heatmap", "Stats", "Objectives", "Trackers"], cut.FindAll(".insights-switch button").Select(b => b.TextContent));
        Assert.Equal("true", cut.Find("[data-testid=insights-heatmap]").GetAttribute("aria-pressed"));
        Assert.Equal(["Run", "Read"], cut.FindAll("[data-testid=heatmap-panel] .heatmap-name").Select(h => h.TextContent));

        cut.Find("[data-testid=insights-stats]").Click();
        Assert.Equal(Nav.BaseUri + "activities?view=stats&show=stats", Nav.Uri);
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-testid=activity-stats]").Count));
        Assert.Empty(cut.FindAll("[data-testid=heatmap-panel]"));

        cut.Find("[data-testid=insights-objectives]").Click();
        Assert.Equal(Nav.BaseUri + "activities?view=stats&show=objectives", Nav.Uri);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=objectives] [data-testid=goal]")));
        Assert.Contains("Run", cut.Find("[data-testid=goal]").TextContent);

        cut.Find("[data-testid=insights-trackers]").Click();
        Assert.Equal(Nav.BaseUri + "activities?view=stats&show=trackers", Nav.Uri);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tracker-stats-empty]"))); // no tracker yet

        cut.Find("[data-testid=insights-heatmap]").Click();
        Assert.Equal(Nav.BaseUri + "activities?view=stats", Nav.Uri);
    }

    [Fact]
    public void A_stats_card_per_activity_with_times_hours_and_streaks()
    {
        var guitar = Daily("Guitar", "🎸");
        guitar.Kind = ActivityKind.Quantity;
        guitar.Unit = "min";
        Sync(Tracker.SaveActivityAsync(guitar));
        var run = Daily("Run");
        Sync(Tracker.LogAsync(guitar.Id, 45, at: Today.AddDays(-1).ToDateTime(new TimeOnly(9, 0))));
        Sync(Tracker.LogAsync(guitar.Id, 45, at: Today.ToDateTime(new TimeOnly(9, 0))));
        Sync(Tracker.LogAsync(run.Id, at: Today.ToDateTime(new TimeOnly(9, 0))));
        Nav.NavigateTo("activities?view=stats&show=stats");

        var cut = Render<ActivitiesPage>();

        var cards = cut.FindAll("[data-testid=activity-stats]");
        Assert.Equal(["Guitar", "Run"], cards.Select(c => c.QuerySelector(".heatmap-name")!.TextContent));
        var week = cards[0].QuerySelector("[data-testid=activity-stats-week]")!;
        Assert.Contains("1", week.TextContent); // the week starts today
        Assert.Equal("0.8 h", week.QuerySelector("[data-testid=activity-stats-hours]")!.TextContent);
        Assert.Equal("1.5 h", cards[0].QuerySelector("[data-testid=activity-stats-lifetime] [data-testid=activity-stats-hours]")!.TextContent);
        Assert.Contains("2", cards[0].QuerySelector("[data-testid=activity-stats-lifetime]")!.TextContent);
        Assert.Equal("2", cards[0].QuerySelector("[data-testid=stat-current-streak]")!.TextContent);
        Assert.Equal("2", cards[0].QuerySelector("[data-testid=stat-best-streak]")!.TextContent);
        Assert.Empty(cards[1].QuerySelectorAll("[data-testid=activity-stats-hours]")); // a check has no hours
        Assert.Empty(cut.FindAll("[data-testid=goal]")); // in Objectives
    }

    [Fact]
    public void Objectives_list_the_activities_with_a_goal_only()
    {
        Daily("Read");
        Nav.NavigateTo("activities?view=stats&show=objectives");

        var cut = Render<ActivitiesPage>();

        Assert.Empty(cut.FindAll("[data-testid=goal]"));
        Assert.NotNull(cut.Find("[data-testid=insights-empty]"));
    }

    [Fact]
    public void The_editor_goes_back_to_the_list()
    {
        var run = Daily("Run");

        Nav.NavigateTo($"activities/{run.Id}");
        Render<ActivityEditorPage>(p => p.Add(x => x.Id, run.Id)).Find("[data-testid=activity-form]").Submit();
        Assert.Equal(Nav.BaseUri + "activities", Nav.Uri);

        Nav.NavigateTo($"activities/{run.Id}?from=today");
        Render<ActivityEditorPage>(p => p.Add(x => x.Id, run.Id)).Find("[data-testid=activity-form]").Submit();
        Assert.Equal(Nav.BaseUri, Nav.Uri);
    }
}
