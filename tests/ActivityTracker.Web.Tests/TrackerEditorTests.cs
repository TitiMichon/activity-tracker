using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace ActivityTracker.Web.Tests;

/// <summary>
/// The reworked tracker editor (#96, #110): essentials first, the goal or limit or the levels next, the rest under Advanced
/// as switches.
/// </summary>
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

    private static T Sync2<T>(Task<T> task) => task.GetAwaiter().GetResult();

    [Fact]
    public void A_new_tracker_has_an_empty_icon_slot_a_name_a_color_dot_and_a_type()
    {
        var cut = Render<TrackerEditorPage>();

        Assert.Equal("", cut.Find("[data-testid=tracker-icon]").GetAttribute("value") ?? "");
        Assert.Equal("Name", cut.Find("[data-testid=tracker-name]").GetAttribute("placeholder"));
        Assert.Equal("button", cut.Find("[data-testid=tracker-color]").TagName.ToLowerInvariant()); // the color wheel's swatch
        Assert.Empty(cut.FindAll("input[type=color]")); // not the browser's picker, in the phone's language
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
    public void A_check_tracker_says_when_it_is_due_under_its_type()
    {
        var cut = Render<TrackerEditorPage>();

        var when = cut.Find("[data-testid=tracker-when]");
        Assert.Null(when.Closest("details")); // not under Advanced
        Assert.Equal(["Every day", "Some days", "Every N"], when.QuerySelectorAll(".segmented button").Select(b => b.TextContent));
        Assert.True(cut.Find("[data-testid=tracker-when-Daily]").ClassList.Contains("active")); // the default (#162)
        Assert.Equal("1", cut.Find("[data-testid=tracker-times]").GetAttribute("value"));

        cut.Find("[data-testid=tracker-when-Weekly]").Click();
        Assert.True(cut.Find("[data-testid=tracker-day-Monday]").ClassList.Contains("active")); // today's weekday to start
        cut.Find("[data-testid=tracker-day-Monday]").Click();
        cut.Find("[data-testid=tracker-day-Tuesday]").Click();
        cut.Find("[data-testid=tracker-day-Friday]").Click();
        cut.Find("[data-testid=tracker-name]").Input("Bins");
        cut.Find("form").Submit();

        var bins = Assert.Single(Tracker.Activities).Schedule;
        Assert.Equal(Frequency.Weekly, bins.Frequency);
        Assert.Equal([DayOfWeek.Tuesday, DayOfWeek.Friday], bins.DaysOfWeek.Order());
    }

    [Fact]
    public void Every_N_days_and_times_per_day_are_saved()
    {
        var litter = AddTracker(Check("Litter"));
        var cut = Edit(litter);

        cut.Find("[data-testid=tracker-when-EveryNDays]").Click();
        cut.Find("[data-testid=tracker-interval]").Change("3");
        cut.Find("[data-testid=tracker-times]").Change("2");
        cut.Find("form").Submit();

        var schedule = Tracker.GetActivity(litter.Id)!.Schedule;
        Assert.Equal((Frequency.EveryNDays, 3, 2), (schedule.Frequency, schedule.Interval, schedule.TimesPerDay));
    }

    [Fact]
    public void Every_day_once_is_the_tracker_of_before_and_twice_is_a_plan()
    {
        var stretch = AddTracker(Check("Stretch"));
        Edit(stretch).Find("form").Submit();
        Assert.Equal(Frequency.None, Tracker.GetActivity(stretch.Id)!.Schedule.Frequency); // unchanged: no ring, every day

        var cut = Edit(stretch);
        cut.Find("[data-testid=tracker-times]").Change("2");
        cut.Find("form").Submit();
        var schedule = Tracker.GetActivity(stretch.Id)!.Schedule;
        Assert.Equal((Frequency.Daily, 2), (schedule.Frequency, schedule.TimesPerDay));
    }

    [Fact]
    public void Only_a_check_tracker_keeps_a_plan()
    {
        var water = AddTracker(Check("Water", Frequency.Daily));
        var cut = Edit(water);

        cut.Find("[data-testid=tracker-kind-Quantity]").Click();
        Assert.Empty(cut.FindAll("[data-testid=tracker-when]"));
        cut.Find("form").Submit();

        Assert.Equal(Frequency.None, Tracker.GetActivity(water.Id)!.Schedule.Frequency);
    }

    [Fact]
    public void Advanced_is_folded_and_holds_switches()
    {
        var cut = Edit(AddTracker(Check("Stretch")));

        var advanced = cut.Find("[data-testid=tracker-advanced]");
        Assert.Equal("details", advanced.TagName.ToLowerInvariant());
        Assert.False(advanced.HasAttribute("open"));
        foreach (var id in new[] { "tracker-paused", "tracker-show-calendar", "tracker-calendar-background", "tracker-show-icon" })
        {
            var toggle = advanced.QuerySelector($"[data-testid={id}]")!;
            Assert.Equal(("checkbox", "switch"), (toggle.GetAttribute("type"), toggle.GetAttribute("role")));
        }

        Assert.Empty(advanced.QuerySelectorAll("input[type=checkbox]:not([role=switch])"));
        Assert.Equal(
            ["Paused", "Show in calendar", "Use tracker color as calendar background", "Show only icon on Today", "Retroactive"],
            advanced.QuerySelectorAll(".toggle-text").Select(t => t.TextContent.Trim()));
        Assert.Null(advanced.QuerySelector("[data-testid=tracker-scale-colors]")); // Scale only
        Assert.False(cut.Find("[data-testid=tracker-paused]").HasAttribute("checked")); // off by default
        Assert.True(cut.Find("[data-testid=tracker-show-calendar]").HasAttribute("checked"));
        Assert.False(cut.Find("[data-testid=tracker-show-icon]").HasAttribute("checked")); // icon and name by default (#109)
        Assert.Equal("30", cut.Find("[data-testid=tracker-editable-days]").GetAttribute("value"));

        // No group and no objective any more.
        Assert.Empty(cut.FindAll("[data-testid=tracker-group]"));
        Assert.Empty(cut.FindAll("[data-testid=tracker-has-goal]"));
        Assert.DoesNotContain("Objective", cut.Markup);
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
        cut.Find("[data-testid=tracker-editable-days]").Change("7");
        cut.Find("form").Submit();

        var saved = Tracker.GetActivity(mood.Id)!;
        Assert.False(saved.UseScaleColors);
        Assert.True(saved.ShowIconOnToday);
        Assert.True(saved.CalendarBackground);
        Assert.True(saved.HideFromCalendar);
        Assert.Equal(7, saved.EditableDays);
        Assert.False(saved.Archived);
    }

    [Fact]
    public void Paused_takes_the_tracker_off_today_and_back()
    {
        var stretch = AddTracker(Check("Stretch"));

        var cut = Edit(stretch);
        cut.Find("[data-testid=tracker-paused]").Change(true);
        cut.Find("form").Submit();
        Assert.True(Tracker.GetActivity(stretch.Id)!.Archived);
        Assert.Empty(Tracker.Trackers());

        cut = Edit(stretch);
        Assert.True(cut.Find("[data-testid=tracker-paused]").HasAttribute("checked"));
        cut.Find("[data-testid=tracker-paused]").Change(false);
        cut.Find("form").Submit();
        Assert.Equal([stretch.Id], Tracker.Trackers().Select(t => t.Id));
    }

    [Fact]
    public void Saving_drops_the_objective_the_unit_and_the_step()
    {
        var water = Quantity("Water", "ml");
        water.DefaultValue = 250;
        water.Goal = new Goal { Period = GoalPeriod.Week, Metric = GoalMetric.Sum, Target = 10 };
        AddTracker(water);

        Edit(water).Find("form").Submit();

        var saved = Tracker.GetActivity(water.Id)!;
        Assert.Equal(((Goal?)null, (string?)null, (double?)null), (saved.Goal, saved.Unit, saved.DefaultValue));
    }

    [Fact]
    public void The_calendar_background_switch_names_the_tracker_that_has_it_now()
    {
        var mood = ActivityTemplates.Create("mood", Today);
        mood.CalendarBackground = true;
        AddTracker(mood);
        var energy = AddTracker(Check("Energy"));

        Assert.Equal("(now: Mood)", Edit(energy).Find("[data-testid=tracker-calendar-background-now]").TextContent.Trim());
        Assert.Empty(Edit(mood).FindAll("[data-testid=tracker-calendar-background-now]")); // itself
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
    public void Quantity_has_a_goal_or_a_limit_and_no_unit_nor_step()
    {
        var cut = Render<TrackerEditorPage>();
        Assert.Empty(cut.FindAll("[data-testid=tracker-amounts]"));

        cut.Find("[data-testid=tracker-kind-Quantity]").Click();
        Assert.Empty(cut.FindAll("[data-testid=tracker-unit]"));
        Assert.Empty(cut.FindAll("[data-testid=tracker-step]"));
        Assert.Equal("true", cut.Find("[data-testid=tracker-goal-mode]").GetAttribute("aria-pressed")); // a goal by default
        Assert.Equal("Goal", cut.Find("[data-testid=tracker-amount]").GetAttribute("placeholder"));

        cut.Find("[data-testid=tracker-name]").Input("Coffee");
        cut.Find("[data-testid=tracker-amount]").Change("3");
        cut.Find("[data-testid=tracker-limit-mode]").Click();
        Assert.Equal("Limit", cut.Find("[data-testid=tracker-amount]").GetAttribute("placeholder"));
        Assert.Equal("3", cut.Find("[data-testid=tracker-amount]").GetAttribute("value")); // the value stays
        cut.Find("form").Submit();

        var coffee = Assert.Single(Tracker.Activities);
        Assert.Equal(((double?)null, 3.0, (string?)null, (double?)null), (coffee.DailyGoal, coffee.DailyLimit!.Value, coffee.Unit, coffee.DefaultValue));
    }

    [Fact]
    public void A_tracker_with_both_a_goal_and_a_limit_keeps_the_goal_it_shows()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.DailyGoal = 1;
        coffee.DailyLimit = 3;
        AddTracker(coffee);

        var cut = Edit(coffee);
        Assert.Equal("true", cut.Find("[data-testid=tracker-goal-mode]").GetAttribute("aria-pressed"));
        Assert.Equal("1", cut.Find("[data-testid=tracker-amount]").GetAttribute("value"));
        cut.Find("form").Submit();

        var saved = Tracker.GetActivity(coffee.Id)!;
        Assert.Equal((1.0, (double?)null), (saved.DailyGoal!.Value, saved.DailyLimit));

        var smoke = Quantity("Cigarettes", "");
        smoke.DailyLimit = 0;
        AddTracker(smoke);
        cut = Edit(smoke);
        Assert.Equal("true", cut.Find("[data-testid=tracker-limit-mode]").GetAttribute("aria-pressed"));
        Assert.Equal("0", cut.Find("[data-testid=tracker-amount]").GetAttribute("value"));
    }

    [Fact]
    public void Another_type_drops_the_goal_and_limit()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.DailyGoal = 1;
        AddTracker(coffee);

        var cut = Edit(coffee);
        cut.Find("[data-testid=tracker-kind-Check]").Click();
        cut.Find("form").Submit();

        var saved = Tracker.GetActivity(coffee.Id)!;
        Assert.Equal((ActivityKind.Check, (double?)null, (double?)null, (string?)null), (saved.Kind, saved.DailyGoal, saved.DailyLimit, saved.Unit));
    }

    [Fact]
    public void The_color_wheel_picks_a_hue_on_its_disc_and_a_lightness_on_its_bar()
    {
        var stretch = Check("Stretch");
        stretch.Color = "#808080";
        AddTracker(stretch);
        var cut = Edit(stretch);
        Assert.Empty(cut.FindAll("[data-testid=color-wheel]"));

        cut.Find("[data-testid=tracker-color]").Click();
        var size = ColorWheel.Size;
        cut.Find("[data-testid=color-wheel-disc]").PointerDown(new PointerEventArgs { OffsetX = size, OffsetY = size / 2, PointerType = "touch" });
        var gray = ColorMath.FromHex("#808080").Lightness;
        Assert.Equal($"--c:{ColorMath.ToHex(new Hsl(90, 1, gray))}", cut.Find("[data-testid=tracker-color]").GetAttribute("style")); // right edge: hue 90°, full

        // Dragging to the top: red. Once let go, moves change nothing.
        cut.Find("[data-testid=color-wheel-disc]").PointerMove(new PointerEventArgs { OffsetX = size / 2, OffsetY = 0, PointerType = "touch", Buttons = 1 });
        var red = $"--c:{ColorMath.ToHex(new Hsl(0, 1, gray))}";
        Assert.Equal(red, cut.Find("[data-testid=tracker-color]").GetAttribute("style"));
        cut.Find("[data-testid=color-wheel-disc]").PointerUp(new PointerEventArgs { PointerType = "touch" });
        cut.Find("[data-testid=color-wheel-disc]").PointerMove(new PointerEventArgs { OffsetX = 0, OffsetY = size / 2, PointerType = "mouse" });
        Assert.Equal(red, cut.Find("[data-testid=tracker-color]").GetAttribute("style"));

        cut.Find("[data-testid=color-wheel-bar]").PointerDown(new PointerEventArgs { OffsetY = size * .75, PointerType = "mouse", Buttons = 1 });
        Assert.Equal("--c:#800000", cut.Find("[data-testid=tracker-color]").GetAttribute("style")); // a quarter up: darker

        cut.Find("[data-testid=color-wheel-close]").Click();
        Assert.Empty(cut.FindAll("[data-testid=color-wheel]"));
        cut.Find("form").Submit();
        Assert.Equal("#800000", Tracker.GetActivity(stretch.Id)!.Color);
    }

    [Fact]
    public void Scale_levels_are_round_boxes_with_a_color_an_icon_and_a_name()
    {
        var cut = Render<TrackerEditorPage>();
        cut.Find("[data-testid=tracker-kind-Scale]").Click();

        var levels = cut.FindAll("[data-testid=tracker-level]");
        Assert.Equal(5, levels.Count);
        Assert.All(levels, l => Assert.NotNull(l.QuerySelector(".te-level-box .cw-swatch")));
        Assert.Equal(["Awful", "Bad", "Okay", "Good", "Great"], cut.FindAll("[data-testid=tracker-level-name]").Select(i => i.GetAttribute("value")));
        Assert.Empty(cut.FindAll("[aria-label='Option score']"));

        cut.Find("[data-testid=tracker-add-level]").Click();
        Assert.Equal(6, cut.FindAll("[data-testid=tracker-level]").Count);
        cut.Find("[aria-label='Level 6 icon']").Input("🤩");
        cut.Find("[aria-label='Level 6 name']").Input("Amazing");
        cut.Find("[aria-label='Level 1 name']").Input("Terrible");

        cut.Find("[data-testid=tracker-name]").Input("Mood 2");
        cut.Find("form").Submit();

        var saved = Assert.Single(Tracker.Activities);
        Assert.Equal(6, saved.Options.Count);
        Assert.Equal(("🤩", "Amazing", 6.0), (saved.Options[5].Icon, saved.Options[5].Label, saved.Options[5].Score));
        Assert.Equal("Terrible", saved.Options[0].Label);
    }

    [Fact]
    public void A_level_color_comes_from_the_color_wheel()
    {
        var cut = Render<TrackerEditorPage>();
        cut.Find("[data-testid=tracker-kind-Scale]").Click();

        cut.Find("[aria-label='Level 2 color']").Click();
        cut.Find("[data-testid=color-wheel-disc]").PointerDown(new PointerEventArgs { OffsetX = ColorWheel.Size / 2, OffsetY = 0, PointerType = "mouse", Buttons = 1 });
        cut.Find("[data-testid=color-wheel-close]").Click();

        var red = ColorMath.ToHex(ColorMath.FromHex(ActivityTemplates.MoodLevels[1].Color) with { Hue = 0, Saturation = 1 });
        Assert.Contains($"--c:{red}", cut.FindAll("[data-testid=tracker-level]")[1].GetAttribute("style")); // the top: red, as light
        Assert.Empty(cut.FindAll("[data-testid=tracker-reset][disabled]")); // changed: Reset is on, and asks first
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
