using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>The reworked tracker editor (#96): essentials first, amounts or levels next, the rest under Advanced.</summary>
public class TrackerEditorTests : WebTestBase
{
    private Activity AddTracker(Activity activity)
    {
        activity.IsTracker = true;
        return Add(activity);
    }

    private static Activity Quantity(string name, string unit) => new()
    {
        Name = name, Kind = ActivityKind.Quantity, Unit = unit, StartDate = Today.AddDays(-30),
    };

    private IRenderedComponent<TrackerEditorPage> Edit(Activity tracker) =>
        Render<TrackerEditorPage>(p => p.Add(x => x.Id, tracker.Id));

    [Fact]
    public void A_new_tracker_has_an_empty_icon_slot_a_name_a_color_dot_and_a_type()
    {
        var cut = Render<TrackerEditorPage>();

        Assert.Equal("", cut.Find("[data-testid=tracker-icon]").GetAttribute("value") ?? "");
        Assert.Equal("Name", cut.Find("[data-testid=tracker-name]").GetAttribute("placeholder"));
        Assert.Equal("color", cut.Find("[data-testid=tracker-color]").GetAttribute("type"));
        Assert.Equal(["✓ Check", "# Quantity", "☺ Scale"], cut.FindAll(".te-kind button").Select(b => b.TextContent));
        Assert.Empty(cut.FindAll(".field > span")); // no labelled boxes
        Assert.Empty(cut.FindAll("p")); // no helper text

        cut.Find("[data-testid=tracker-name]").Input("Stretch");
        cut.Find("form").Submit();

        var saved = Assert.Single(Tracker.Activities);
        Assert.True(saved.IsTracker);
        Assert.Equal("", saved.Icon);
        Assert.Equal(ActivityKind.Check, saved.Kind);
    }

    [Fact]
    public void The_icon_slot_keeps_the_last_emoji_typed()
    {
        var cut = Render<TrackerEditorPage>();

        cut.Find("[data-testid=tracker-icon]").Input("🙂");
        cut.Find("[data-testid=tracker-icon]").Input("🙂💧");
        cut.Find("[data-testid=tracker-name]").Input("Water");
        cut.Find("form").Submit();

        Assert.Equal("💧", Assert.Single(Tracker.Activities).Icon);
    }

    [Fact]
    public void Periodicity_archive_description_and_the_tracker_checkbox_are_gone()
    {
        var cut = Edit(AddTracker(Check("Stretch", Frequency.Daily)));

        Assert.Empty(cut.FindAll("[data-testid=activity-frequency]"));
        Assert.DoesNotContain("Periodicity", cut.Markup);
        Assert.DoesNotContain("Description", cut.Markup);
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Contains("Archive"));
        Assert.Empty(cut.FindAll("[data-testid=activity-is-tracker]"));
    }

    [Fact]
    public void Advanced_is_folded_and_holds_the_extras()
    {
        var cut = Edit(AddTracker(Check("Stretch")));

        var advanced = cut.Find("[data-testid=tracker-advanced]");
        Assert.Equal("details", advanced.TagName.ToLowerInvariant());
        Assert.False(advanced.HasAttribute("open"));
        foreach (var id in new[] { "tracker-active", "tracker-show-calendar", "tracker-calendar-background", "tracker-show-icon", "tracker-has-goal", "tracker-group" })
        {
            Assert.NotNull(advanced.QuerySelector($"[data-testid={id}]"));
        }

        Assert.Null(advanced.QuerySelector("[data-testid=tracker-scale-colors]")); // Scale only
        Assert.False(cut.Find("[data-testid=tracker-show-icon]").HasAttribute("checked")); // icon and name by default (#109)
    }

    [Fact]
    public void Advanced_options_are_saved()
    {
        var mood = AddTracker(ActivityTemplates.Create("mood", Today));
        var cut = Edit(mood);

        Assert.True(cut.Find("[data-testid=tracker-scale-colors]").HasAttribute("checked"));
        cut.Find("[data-testid=tracker-scale-colors]").Change(false);
        cut.Find("[data-testid=tracker-show-icon]").Change(true);
        cut.Find("[data-testid=tracker-calendar-background]").Change(true);
        cut.Find("[data-testid=tracker-show-calendar]").Change(false);
        cut.Find("[data-testid=tracker-has-goal]").Change(true);
        cut.Find("[data-testid=goal-target]").Change("5");
        cut.Find("[data-testid=goal-period]").Change(nameof(GoalPeriod.Week));
        cut.Find("form").Submit();

        var saved = Tracker.GetActivity(mood.Id)!;
        Assert.False(saved.UseScaleColors);
        Assert.True(saved.ShowIconOnToday);
        Assert.True(saved.CalendarBackground);
        Assert.True(saved.HideFromCalendar);
        Assert.Equal((GoalPeriod.Week, GoalMetric.Count, 5.0, GoalDirection.AtLeast), (saved.Goal!.Period, saved.Goal.Metric, saved.Goal.Target, saved.Goal.Direction));
    }

    [Fact]
    public void Turning_on_the_calendar_background_turns_it_off_on_the_other_tracker()
    {
        var mood = ActivityTemplates.Create("mood", Today);
        mood.CalendarBackground = true;
        AddTracker(mood);
        var energy = AddTracker(Check("Energy"));

        var cut = Edit(energy);
        cut.Find("[data-testid=tracker-calendar-background]").Change(true);
        cut.Find("form").Submit();

        Assert.Equal(energy.Id, Tracker.CalendarBackgroundTracker()?.Id);
        Assert.False(Tracker.GetActivity(mood.Id)!.CalendarBackground);
    }

    [Fact]
    public void Quantity_has_a_unit_a_step_a_goal_and_a_limit()
    {
        var cut = Render<TrackerEditorPage>();
        Assert.Empty(cut.FindAll("[data-testid=tracker-amounts]"));

        cut.Find("[data-testid=tracker-kind-Quantity]").Click();
        cut.Find("[data-testid=tracker-name]").Input("Coffee");
        cut.Find("[data-testid=tracker-unit]").Change("cups");
        cut.Find("[data-testid=tracker-step]").Change("1");
        cut.Find("[data-testid=tracker-goal]").Change("1");
        cut.Find("[data-testid=tracker-limit]").Change("3");
        cut.Find("form").Submit();

        var coffee = Assert.Single(Tracker.Activities);
        Assert.Equal(("cups", 1.0, 1.0, 3.0), (coffee.Unit, coffee.DefaultValue!.Value, coffee.DailyGoal!.Value, coffee.DailyLimit!.Value));
    }

    [Fact]
    public void Another_type_drops_the_goal_and_limit()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.DailyGoal = 1;
        coffee.DailyLimit = 3;
        AddTracker(coffee);

        var cut = Edit(coffee);
        cut.Find("[data-testid=tracker-kind-Check]").Click();
        cut.Find("form").Submit();

        var saved = Tracker.GetActivity(coffee.Id)!;
        Assert.Equal((ActivityKind.Check, (double?)null, (double?)null, (string?)null), (saved.Kind, saved.DailyGoal, saved.DailyLimit, saved.Unit));
    }

    [Fact]
    public void Scale_levels_have_a_color_and_an_icon_but_no_label()
    {
        var cut = Render<TrackerEditorPage>();
        cut.Find("[data-testid=tracker-kind-Scale]").Click();

        Assert.Equal(5, cut.FindAll("[data-testid=tracker-level]").Count);
        Assert.Empty(cut.FindAll("[aria-label='Option label']"));
        Assert.Empty(cut.FindAll("[aria-label='Option score']"));
        cut.Find("[data-testid=tracker-add-level]").Click();
        Assert.Equal(6, cut.FindAll("[data-testid=tracker-level]").Count);
        cut.Find("[aria-label='Level 6 icon']").Input("🤩");

        cut.Find("[data-testid=tracker-name]").Input("Mood 2");
        cut.Find("form").Submit();

        var saved = Assert.Single(Tracker.Activities);
        Assert.Equal(6, saved.Options.Count);
        Assert.Equal(("🤩", "", 6.0), (saved.Options[5].Icon, saved.Options[5].Label, saved.Options[5].Score));
    }

    [Fact]
    public void Reset_puts_the_mood_levels_back_after_a_confirmation_once_they_were_changed()
    {
        var cut = Render<TrackerEditorPage>();
        cut.Find("[data-testid=tracker-kind-Scale]").Click();
        Assert.True(cut.Find("[data-testid=tracker-reset]").HasAttribute("disabled")); // nothing to reset

        cut.Find("[aria-label='Remove level 1']").Click();
        Assert.Equal(4, cut.FindAll("[data-testid=tracker-level]").Count);
        var reset = cut.FindAll("button").Single(b => b.TextContent.Trim() == "Reset");
        reset.Click();
        Assert.Equal(4, cut.FindAll("[data-testid=tracker-level]").Count); // asks first
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Replace the levels?").Click();

        Assert.Equal(5, cut.FindAll("[data-testid=tracker-level]").Count);
        Assert.True(cut.Find("[data-testid=tracker-reset]").HasAttribute("disabled"));
    }

    [Fact]
    public void The_tracker_row_shows_a_check_at_the_goal_and_a_cross_at_the_limit()
    {
        var water = Quantity("Water", "glasses");
        water.DailyGoal = 2;
        AddTracker(water);
        var coffee = Quantity("Coffee", "cups");
        coffee.DailyLimit = 1;
        AddTracker(coffee);
        Sync(Tracker.StepTrackerAsync(water.Id, +1));
        Sync(Tracker.StepTrackerAsync(coffee.Id, +1));

        var cut = Render<TrackerRow>();
        var circles = cut.FindAll(".tracker-circle").Take(2).ToList();
        Assert.Empty(circles[0].QuerySelectorAll("[data-testid=tracker-goal-mark]"));
        Assert.NotNull(circles[1].QuerySelector("[data-testid=tracker-limit-mark]"));
        Assert.Equal("Coffee: 1 of at most 1", circles[1].GetAttribute("aria-label"));

        Sync(Tracker.StepTrackerAsync(water.Id, +1));
        var reached = cut.FindAll(".tracker-circle")[0];
        Assert.NotNull(reached.QuerySelector("[data-testid=tracker-goal-mark]"));
        Assert.Equal("Water: 2 of 2, reached", reached.GetAttribute("aria-label"));
    }
}
