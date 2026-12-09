using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using AngleSharp.Dom;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>What a tracker's circle on Today shows in each state, and what goes under it (#97).</summary>
public class TrackerCircleTests : WebTestBase
{
    private Activity AddTracker(Activity activity)
    {
        activity.IsTracker = true;
        activity.StartDate = Today;
        return Add(activity);
    }

    private static IElement Circle(IRenderedComponent<TrackerRow> cut) => cut.Find("[data-testid=tracker] .tracker-circle");

    private static void Tap(IRenderedComponent<TrackerRow> cut, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            Circle(cut).Click();
        }
    }

    [Fact]
    public void A_check_tracker_shows_a_check_mark_in_its_color()
    {
        AddTracker(new Activity { Name = "Stretch", Icon = "", Color = "#4f46e5", Kind = ActivityKind.Check });
        var cut = Render<TrackerRow>();
        Assert.Empty(cut.FindAll("[data-testid=tracker-check-mark]"));

        Tap(cut);

        var circle = Circle(cut);
        Assert.Equal("_content/ActivityTracker.UI/img/tab-todo.png", circle.QuerySelector("[data-testid=tracker-check-mark] img")?.GetAttribute("src")); // the pixel check (#254)
        Assert.Equal("", circle.TextContent.Trim()); // only the mark
        Assert.Equal("--fill:#4f46e5;--ink:#ffffff", circle.GetAttribute("style"));
        Assert.Equal("Stretch: done", circle.GetAttribute("aria-label"));
    }

    [Fact]
    public void Tapping_a_checked_tracker_unchecks_it()
    {
        AddTracker(new Activity { Name = "Stretch", Icon = "", Kind = ActivityKind.Check });
        var cut = Render<TrackerRow>();

        Tap(cut, 2);

        var circle = Circle(cut);
        Assert.Empty(circle.QuerySelectorAll("[data-testid=tracker-check-mark]"));
        Assert.Contains("empty", circle.ClassName);
        Assert.Equal("Stretch: nothing yet", circle.GetAttribute("aria-label"));
        Assert.Empty(Tracker.Entries);
    }

    [Fact]
    public void A_check_tracker_with_a_daily_objective_still_shows_a_check()
    {
        AddTracker(new Activity
        {
            Name = "Stretch", Icon = "", Kind = ActivityKind.Check,
            Goal = new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Count, Target = 1 },
        });
        var cut = Render<TrackerRow>();

        Tap(cut);

        var circle = Circle(cut);
        Assert.NotNull(circle.QuerySelector("[data-testid=tracker-check-mark]"));
        Assert.Empty(circle.QuerySelectorAll(".tracker-total"));
        Assert.Equal("Stretch: done", circle.GetAttribute("aria-label"));
    }

    [Fact]
    public void A_quantity_at_its_goal_gets_a_small_check_and_keeps_counting()
    {
        AddTracker(new Activity { Name = "Water", Icon = "💧", Kind = ActivityKind.Quantity, DefaultValue = 1, DailyGoal = 2 });
        var cut = Render<TrackerRow>();

        Tap(cut);
        Assert.Empty(cut.FindAll("[data-testid=tracker-goal-mark]"));
        Assert.Equal("1", Circle(cut).TextContent.Trim());

        Tap(cut, 2);

        var total = Circle(cut).QuerySelector(".tracker-total")!;
        Assert.Equal("3", total.TextContent.Trim());
        Assert.NotNull(total.QuerySelector("[data-testid=tracker-goal-mark]")); // at the top left of the number
        Assert.Equal("Water: 3 of 2, reached", Circle(cut).GetAttribute("aria-label"));
    }

    [Fact]
    public void A_quantity_at_its_limit_gets_a_cross_then_turns_red_past_it()
    {
        AddTracker(new Activity { Name = "Coffee", Icon = "", Kind = ActivityKind.Quantity, DefaultValue = 1, DailyGoal = 1, DailyLimit = 2 });
        var cut = Render<TrackerRow>();

        Tap(cut, 2);
        var circle = Circle(cut);
        Assert.NotNull(circle.QuerySelector("[data-testid=tracker-limit-mark]"));
        Assert.Empty(circle.QuerySelectorAll("[data-testid=tracker-goal-mark]")); // the cross wins over the check
        Assert.DoesNotContain("over", circle.ClassName);

        Tap(cut);
        circle = Circle(cut);
        Assert.Contains("over", circle.ClassName);
        Assert.NotNull(circle.QuerySelector("[data-testid=tracker-limit-mark]"));
        Assert.Equal("3", circle.TextContent.Trim());
    }

    [Fact]
    public void A_long_number_gets_a_smaller_font()
    {
        AddTracker(new Activity { Name = "Steps", Icon = "", Kind = ActivityKind.Quantity, DefaultValue = 1500 });
        var cut = Render<TrackerRow>();

        Tap(cut);

        Assert.Contains("long", Circle(cut).QuerySelector(".tracker-total")!.ClassName);
    }

    [Fact]
    public void A_scale_shows_the_level_emoji_in_the_level_color()
    {
        AddTracker(new Activity
        {
            Name = "Energy", Icon = "", Color = "#64748b", Kind = ActivityKind.Scale,
            Options = [new() { Label = "Low", Icon = "🪫", Color = "#ef4444" }, new() { Label = "High", Icon = "", Color = "#facc15" }],
        });
        var cut = Render<TrackerRow>();

        Tap(cut);
        var circle = Circle(cut);
        Assert.Equal("🪫", circle.QuerySelector(".tracker-icon")!.TextContent);
        Assert.StartsWith("--fill:#ef4444;", circle.GetAttribute("style"));

        Tap(cut); // a level without an emoji: only its color, with dark marks on a light color
        circle = Circle(cut);
        Assert.Empty(circle.QuerySelectorAll(".tracker-icon"));
        Assert.Equal("", circle.TextContent.Trim());
        Assert.Equal("--fill:#facc15;--ink:#111111", circle.GetAttribute("style"));
    }

    [Fact]
    public void A_scale_without_scale_colors_keeps_its_own_color()
    {
        var mood = ActivityTemplates.Create("mood", Today);
        mood.UseScaleColors = false;
        mood.Color = "#14b8a6";
        AddTracker(mood);
        var cut = Render<TrackerRow>();

        Tap(cut);

        Assert.StartsWith("--fill:#14b8a6;", Circle(cut).GetAttribute("style"));
        Assert.Equal("Mood: Awful", Circle(cut).GetAttribute("aria-label"));
    }

    [Fact]
    public void Under_the_circle_the_icon_and_the_name_or_only_the_icon_when_asked()
    {
        AddTracker(new Activity { Name = "Stretch", Icon = "", SortOrder = 0 });
        AddTracker(new Activity { Name = "Water", Icon = "💧", SortOrder = 1 });
        AddTracker(new Activity { Name = "Coffee", Icon = "☕", ShowIconOnToday = true, SortOrder = 2 });
        AddTracker(new Activity { Name = "Read", Icon = "", ShowIconOnToday = true, SortOrder = 3 });
        var cut = Render<TrackerRow>();

        var labels = cut.FindAll("[data-testid=tracker] .tracker-name");
        // No icon: the name.
        Assert.Null(labels[0].QuerySelector(".tracker-label-icon"));
        Assert.Equal("Stretch", labels[0].QuerySelector(".tracker-label-text")!.TextContent);
        // The icon and the name, on one line.
        Assert.Contains("both", labels[1].ClassList);
        Assert.Equal("💧", labels[1].QuerySelector(".tracker-label-icon")!.TextContent);
        Assert.Equal("Water", labels[1].QuerySelector(".tracker-label-text")!.TextContent);
        // Only the icon: the name stays for assistive tools.
        Assert.DoesNotContain("both", labels[2].ClassList);
        Assert.Equal("☕", labels[2].QuerySelector(".tracker-label-icon")!.TextContent);
        Assert.Null(labels[2].QuerySelector(".tracker-label-text"));
        Assert.Equal("Coffee", labels[2].QuerySelector(".sr-only")!.TextContent);
        // Only the icon, but there is none: the name.
        Assert.Equal("Read", labels[3].QuerySelector(".tracker-label-text")!.TextContent);
        Assert.All(labels, l => Assert.Equal(l.QuerySelector(".tracker-label-text, .sr-only")!.TextContent, l.GetAttribute("title")));
    }

    [Fact]
    public void An_inactive_tracker_is_not_on_today()
    {
        AddTracker(new Activity { Name = "Stretch", Icon = "", Archived = true });
        var cut = Render<TrackerRow>();

        Assert.Empty(cut.FindAll("[data-testid=tracker]"));
        Assert.Single(cut.FindAll("[data-testid=tracker-add]"));
    }
}
