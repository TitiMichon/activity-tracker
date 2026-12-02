using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

public class ActivityEditorTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void Creating_a_quantity_activity_with_goal_and_deadline()
    {
        var cut = Render<ActivityEditorPage>();

        cut.Find("[data-testid=activity-name]").Input("Guitar");
        cut.Find("[data-testid=activity-kind-Quantity]").Click();
        cut.Find("[data-testid=activity-unit]").Input("min");
        cut.Find("[data-testid=activity-default-value]").Change("30");
        cut.Find("[data-testid=activity-icon]").Input("⭐🎸"); // typed after the default: the last emoji wins
        cut.Find("[data-testid=activity-frequency]").Change(nameof(Frequency.Weekly));
        cut.FindAll(".day-toggle").First(b => b.TextContent == "Tu").Click();
        cut.Find("[data-testid=activity-has-deadline]").Change(true);
        cut.Find("[data-testid=activity-deadline]").Change("2026-12-31");
        cut.Find("[data-testid=activity-has-goal]").Change(true);
        cut.Find("[data-testid=goal-target]").Change("120");
        cut.Find("[data-testid=activity-form]").Submit();

        var a = Assert.Single(Tracker.Activities);
        Assert.Equal("Guitar", a.Name);
        Assert.Equal("🎸", a.Icon);
        Assert.Equal(ActivityKind.Quantity, a.Kind);
        Assert.Equal("min", a.Unit);
        Assert.Equal(30, a.DefaultValue);
        Assert.Equal(Frequency.Weekly, a.Schedule.Frequency);
        Assert.Equal([DayOfWeek.Tuesday], a.Schedule.DaysOfWeek);
        Assert.Equal(new DateOnly(2026, 12, 31), a.Deadline);
        Assert.Equal(120, a.Goal!.Target);
        Assert.Equal(GoalMetric.Sum, a.Goal.Metric);
        Assert.Equal(Today, a.StartDate);
        Assert.EndsWith("/activities", Nav.Uri);
    }

    [Fact]
    public void Invalid_form_shows_errors_and_saves_nothing()
    {
        var cut = Render<ActivityEditorPage>();

        cut.Find("[data-testid=activity-form]").Submit();

        Assert.Contains("Name is required", cut.Find("[data-testid=activity-errors]").TextContent);
        Assert.Empty(Tracker.Activities);
    }

    [Fact]
    public void Header_has_icon_name_color_and_type_without_helper_text()
    {
        var cut = Render<ActivityEditorPage>();

        Assert.Equal(["✓ Check", "# Quantity", "☺ Scale"], cut.FindAll(".te-kind button").Select(b => b.TextContent));
        Assert.Equal("true", cut.Find("[data-testid=activity-kind-Check]").GetAttribute("aria-pressed"));
        Assert.Equal("⭐", cut.Find("[data-testid=activity-icon]").GetAttribute("value"));
        Assert.Equal("Name", cut.Find("[data-testid=activity-name]").GetAttribute("placeholder"));
        Assert.Empty(cut.FindAll("small"));
        Assert.Empty(cut.FindAll("p.muted"));
        Assert.Empty(cut.FindAll("[data-testid=activity-unit]")); // Check: no type panel

        cut.Find("[data-testid=activity-color]").Click();
        cut.Find("[data-testid=color-wheel-disc]").PointerDown(new PointerEventArgs { OffsetX = ColorWheel.Size / 2, OffsetY = 0, PointerType = "mouse", Buttons = 1 });
        cut.Find("[data-testid=color-wheel-close]").Click();
        var picked = cut.Find("[data-testid=activity-color]").GetAttribute("style")!.Replace("--c:", "");
        Assert.NotEqual(ColorPicker.Palette[0], picked);
        cut.Find("[data-testid=activity-name]").Input("Sport");
        cut.Find("[data-testid=activity-form]").Submit();

        Assert.Equal(picked, Assert.Single(Tracker.Activities).Color);
    }

    [Fact]
    public void Scale_type_starts_with_the_mood_levels()
    {
        var cut = Render<ActivityEditorPage>();
        cut.Find("[data-testid=activity-kind-Scale]").Click();
        Assert.Equal(5, cut.FindAll("[data-testid=activity-level]").Count);
        Assert.True(cut.Find("[data-testid=activity-reset]").HasAttribute("disabled"));

        cut.Find("[aria-label='Remove level 1']").Click();
        cut.FindAll("[data-testid=activity-level-name]")[0].Input("Low");
        cut.Find("[aria-label='Level 1 icon']").Input("🪫");
        cut.Find("[data-testid=activity-add-level]").Click();
        cut.Find("[data-testid=activity-name]").Input("Energy");
        cut.Find("[data-testid=activity-form]").Submit();
        Assert.Contains("Every option needs a label", cut.Find("[data-testid=activity-errors]").TextContent);

        cut.FindAll("[data-testid=activity-level-name]")[^1].Input("Full");
        cut.Find("[data-testid=activity-form]").Submit();

        var options = Assert.Single(Tracker.Activities).Options;
        Assert.Equal(5, options.Count);
        Assert.Equal("Low", options[0].Label);
        Assert.Equal("🪫", options[0].Icon);
        Assert.Equal(6, options[^1].Score); // after the highest
    }

    [Fact]
    public void Reset_puts_back_the_mood_levels_after_a_confirmation()
    {
        var cut = Render<ActivityEditorPage>();
        cut.Find("[data-testid=activity-kind-Scale]").Click();
        cut.Find("[aria-label='Remove level 1']").Click();

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Reset").Click();
        Assert.Equal(4, cut.FindAll("[data-testid=activity-level]").Count);
        cut.FindAll("button").First(b => b.TextContent.Contains("Replace the levels?")).Click();

        Assert.Equal(5, cut.FindAll("[data-testid=activity-level]").Count);
    }

    [Fact]
    public void Quantity_fields_are_cleared_for_other_types()
    {
        var a = Check("Run");
        a.Kind = ActivityKind.Quantity;
        a.Unit = "km";
        a.DefaultValue = 5;
        Add(a);
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, a.Id));
        Assert.Equal("km", cut.Find("[data-testid=activity-unit]").GetAttribute("value"));

        cut.Find("[data-testid=activity-kind-Check]").Click();
        cut.Find("[data-testid=activity-form]").Submit();

        var saved = Tracker.GetActivity(a.Id)!;
        Assert.Null(saved.Unit);
        Assert.Null(saved.DefaultValue);
    }

    [Fact]
    public void Schedule_is_in_sight_and_compact()
    {
        var cut = Render<ActivityEditorPage>();
        var schedule = cut.Find("[data-testid=activity-schedule]");
        Assert.Null(schedule.Closest("details"));
        Assert.Empty(cut.FindAll("[data-testid=activity-times-per-day]")); // anytime: nothing more

        cut.Find("[data-testid=activity-frequency]").Change(nameof(Frequency.EveryNDays));
        cut.Find("[data-testid=activity-interval]").Change("3");
        cut.Find("[data-testid=activity-times-per-day]").Change("2");
        cut.Find("[data-testid=activity-name]").Input("Plants");
        cut.Find("[data-testid=activity-form]").Submit();

        var a = Assert.Single(Tracker.Activities);
        Assert.Equal(Frequency.EveryNDays, a.Schedule.Frequency);
        Assert.Equal(3, a.Schedule.Interval);
        Assert.Equal(2, a.Schedule.TimesPerDay);
    }

    [Fact]
    public void Monthly_schedule_takes_a_day_of_month()
    {
        var cut = Render<ActivityEditorPage>();

        cut.Find("[data-testid=activity-frequency]").Change(nameof(Frequency.Monthly));
        cut.Find("[data-testid=activity-day-of-month]").Change("15");
        cut.Find("[data-testid=activity-name]").Input("Rent");
        cut.Find("[data-testid=activity-form]").Submit();

        Assert.Equal(15, Assert.Single(Tracker.Activities).Schedule.DayOfMonth);
    }

    [Fact]
    public void Advanced_is_folded_and_uses_switches()
    {
        var a = Add(Check("Sport"));
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, a.Id));

        var advanced = cut.Find("details[data-testid=activity-advanced]");
        Assert.False(advanced.HasAttribute("open"));
        foreach (var id in new[] { "activity-has-goal", "activity-has-deadline", "activity-show-calendar", "activity-archived" })
        {
            Assert.Equal("switch", advanced.QuerySelector($"[data-testid={id}]")!.GetAttribute("role"));
        }

        Assert.NotNull(advanced.QuerySelector("[data-testid=activity-group]"));
        Assert.NotNull(advanced.QuerySelector("[data-testid=activity-start]"));
        Assert.NotNull(advanced.QuerySelector("[data-testid=activity-description]"));
        Assert.Empty(cut.FindAll("[data-testid=goal-target]"));
        Assert.Empty(cut.FindAll("[data-testid=activity-deadline]"));
    }

    [Fact]
    public void Advanced_fields_are_saved()
    {
        var a = Add(Check("Sport"));
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, a.Id));

        cut.Find("[data-testid=activity-start]").Change("2026-11-01");
        cut.Find("[data-testid=activity-description]").Change("Twice a week");
        cut.Find("[data-testid=activity-has-goal]").Change(true);
        cut.Find("[data-testid=goal-target]").Change("3");
        cut.Find("[data-testid=goal-period]").Change(nameof(GoalPeriod.Month));
        cut.Find("[data-testid=activity-archived]").Change(true);
        Assert.False(Tracker.GetActivity(a.Id)!.Archived); // only on save
        cut.Find("[data-testid=activity-form]").Submit();

        var saved = Tracker.GetActivity(a.Id)!;
        Assert.Equal(new DateOnly(2026, 11, 1), saved.StartDate);
        Assert.Equal("Twice a week", saved.Description);
        Assert.Equal(3, saved.Goal!.Target);
        Assert.Equal(GoalPeriod.Month, saved.Goal.Period);
        Assert.Equal(GoalMetric.Count, saved.Goal.Metric);
        Assert.True(saved.Archived);
    }

    [Fact]
    public void Switching_off_the_deadline_and_the_goal_clears_them()
    {
        var a = Check("Sport");
        a.Deadline = new DateOnly(2026, 12, 31);
        a.Goal = new Goal { Target = 2 };
        Add(a);
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, a.Id));
        Assert.Equal("2026-12-31", cut.Find("[data-testid=activity-deadline]").GetAttribute("value"));

        cut.Find("[data-testid=activity-has-deadline]").Change(false);
        cut.Find("[data-testid=activity-has-goal]").Change(false);
        cut.Find("[data-testid=activity-form]").Submit();

        var saved = Tracker.GetActivity(a.Id)!;
        Assert.Null(saved.Deadline);
        Assert.Null(saved.Goal);
    }

    [Fact]
    public void A_new_activity_has_no_archive_switch()
    {
        var cut = Render<ActivityEditorPage>();

        Assert.Empty(cut.FindAll("[data-testid=activity-archived]"));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Delete");
    }

    [Fact]
    public void The_reminder_switch_shows_only_for_a_planned_activity()
    {
        var cut = Render<ActivityEditorPage>();
        Assert.Empty(cut.FindAll("[data-testid=activity-has-reminder]"));

        cut.Find("[data-testid=activity-frequency]").Change(nameof(Frequency.Daily));
        cut.Find("[data-testid=activity-has-reminder]").Change(true);
        Assert.Equal("20:00", cut.Find("[data-testid=activity-reminder-time]").GetAttribute("value"));
        cut.Find("[data-testid=activity-has-reminder]").Change(false);

        Assert.Empty(cut.FindAll("[data-testid=activity-reminder-time]"));
    }

    [Fact]
    public void Editing_works_on_a_copy_until_saved()
    {
        var a = Add(Check("Sport"));
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, a.Id));

        cut.Find("[data-testid=activity-name]").Input("Changed");

        Assert.Equal("Sport", Tracker.GetActivity(a.Id)!.Name);
        cut.Find("[data-testid=activity-form]").Submit();
        Assert.Equal("Changed", Tracker.GetActivity(a.Id)!.Name);
    }

    [Fact]
    public void Delete_needs_confirmation()
    {
        var a = Add(Check("Sport"));
        Sync(Tracker.LogAsync(a.Id));
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, a.Id));

        var delete = cut.FindAll("button").First(b => b.TextContent.Trim() == "Delete");
        delete.Click();
        Assert.Single(Tracker.Activities);

        cut.FindAll("button").First(b => b.TextContent.Contains("Delete it")).Click();
        Assert.Empty(Tracker.Activities);
        Assert.Empty(Tracker.Entries);
    }

    [Fact]
    public void Unknown_id_shows_not_found()
    {
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, Guid.NewGuid()));
        Assert.Contains("Activity not found", cut.Markup);
    }

    [Fact]
    public void Template_button_creates_activity_and_opens_it()
    {
        var cut = Render<ActivitiesPage>();

        cut.Find("[data-testid=template-sport]").Click();

        var sport = Assert.Single(Tracker.Activities);
        Assert.Equal("Sport", sport.Name);
        Assert.False(sport.IsTracker);
        Assert.EndsWith($"/activities/{sport.Id}", Nav.Uri);
        Assert.Empty(cut.FindAll("[data-testid=template-mood]")); // on the Track page
    }

    [Fact]
    public void Activities_can_be_reordered()
    {
        Add(Check("A"));
        Add(Check("B"));
        var cut = Render<ActivitiesPage>();

        cut.Find("[aria-label='Move B up']").Click();

        Assert.Equal(["B", "A"], Tracker.Activities.Select(a => a.Name));
    }
}
