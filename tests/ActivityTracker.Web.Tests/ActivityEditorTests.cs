using ActivityTracker.Core.Models;
using ActivityTracker.UI.Pages;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

public class ActivityEditorTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void The_editor_is_short_like_the_tracker_editor()
    {
        var cut = Render<ActivityEditorPage>();

        Assert.Equal("Name", cut.Find("[data-testid=activity-name]").GetAttribute("placeholder"));
        Assert.Equal("button", cut.Find("[data-testid=activity-color]").TagName.ToLowerInvariant());
        Assert.Equal(("30", "min"), (cut.Find("[data-testid=activity-step]").GetAttribute("value"), cut.Find("[data-testid=activity-unit]").GetAttribute("value")));
        Assert.Equal(["Periodicity", "Objective"], cut.FindAll("h2").Select(h => h.TextContent));
        Assert.Empty(cut.FindAll("small")); // no examples nor "(optional)"
        Assert.DoesNotContain("Roadmap", cut.Markup);
        Assert.DoesNotContain("Description", cut.Markup); // #159
        Assert.True(cut.Find("[data-testid=activity-has-goal]").HasAttribute("checked")); // 7 times a week to start (#271)
        Assert.Equal("7", cut.Find("[data-testid=goal-target]").GetAttribute("value"));
        Assert.Equal(nameof(GoalPeriod.Week), cut.Find("[data-testid=goal-period]").GetAttribute("value"));
        Assert.Contains($"{ActivityTracker.Core.Gamification.Rewards.WeeklyObjectiveGold} gold a week", cut.Find("[data-testid=goal-reward]").TextContent);
        Assert.True(cut.Find("[data-testid=goal-add]").HasAttribute("disabled")); // more objectives: coming soon
        Assert.Empty(cut.FindAll("[data-testid=goal-direction]"));

        cut.Find("[data-testid=goal-target]").Change("");
        cut.Find("[data-testid=activity-name]").Input("Piano");
        cut.Find("[data-testid=activity-form]").Submit();
        Assert.Contains("Target must be greater than 0.", cut.Find("[data-testid=activity-errors]").TextContent);
        Assert.Empty(Tracker.Activities);
    }

    [Fact]
    public void Creating_a_quantity_activity_with_goal_and_deadline()
    {
        var cut = Render<ActivityEditorPage>();

        cut.Find("[data-testid=activity-name]").Input("Guitar");
        cut.Find("[data-testid=activity-unit]").Change("min");
        cut.Find("[data-testid=activity-step]").Change("20");
        cut.Find("[data-testid=activity-icon]").Input("🎸");
        cut.Find("[data-testid=activity-frequency]").Change(nameof(Frequency.Weekly));
        cut.FindAll(".day-toggle").First(b => b.TextContent == "Tu").Click();
        cut.Find("[data-testid=activity-deadline]").Change("2026-12-31");
        cut.Find("[data-testid=activity-has-goal]").Change(true);
        cut.Find("[data-testid=goal-metric]").Change(nameof(GoalMetric.Sum));
        cut.Find("[data-testid=goal-target]").Change("120");
        cut.Find("[data-testid=activity-form]").Submit();

        var a = Assert.Single(Tracker.Activities);
        Assert.Equal("Guitar", a.Name);
        Assert.Equal("🎸", a.Icon);
        Assert.Equal(ActivityKind.Quantity, a.Kind);
        Assert.Equal("min", a.Unit);
        Assert.Equal(20, a.DefaultValue);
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
    public void New_activities_are_quantities_of_30_min_with_no_kind_choice()
    {
        var cut = Render<ActivityEditorPage>();

        // Check and Scale are no longer offered (#132).
        Assert.Empty(cut.FindAll(".segmented button"));
        Assert.DoesNotContain("Scale", cut.Markup);
        Assert.DoesNotContain("Done / not done", cut.Markup);
        Assert.Equal("min", cut.Find("[data-testid=activity-unit]").GetAttribute("value"));
        Assert.Equal("30", cut.Find("[data-testid=activity-step]").GetAttribute("value"));

        cut.Find("[data-testid=activity-name]").Input("Piano");
        cut.Find("[data-testid=activity-form]").Submit();

        var a = Assert.Single(Tracker.Activities);
        Assert.Equal((ActivityKind.Quantity, "min", 30d), (a.Kind, a.Unit, a.DefaultValue!.Value));
    }

    [Fact]
    public void The_step_is_required()
    {
        var cut = Render<ActivityEditorPage>();
        cut.Find("[data-testid=activity-name]").Input("Piano");

        cut.Find("[data-testid=activity-step]").Change("");
        cut.Find("[data-testid=activity-form]").Submit();
        Assert.Contains("Step must be greater than 0", cut.Find("[data-testid=activity-errors]").TextContent);

        cut.Find("[data-testid=activity-step]").Change("0");
        cut.Find("[data-testid=activity-form]").Submit();
        Assert.Empty(Tracker.Activities);
    }

    [Fact]
    public void An_existing_check_activity_keeps_its_kind_read_only()
    {
        var sport = Add(Check("Sport"));
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, sport.Id));

        Assert.Equal("✓ Done / not done", cut.Find("[data-testid=activity-kind]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=activity-step]"));
        Assert.Empty(cut.FindAll(".segmented button"));

        cut.Find("[data-testid=activity-name]").Input("Gym");
        cut.Find("[data-testid=activity-form]").Submit();

        var saved = Tracker.GetActivity(sport.Id)!;
        Assert.Equal(("Gym", ActivityKind.Check), (saved.Name, saved.Kind));
    }

    [Fact]
    public void An_existing_scale_activity_keeps_its_options_editor()
    {
        var energy = Add(new Activity
        {
            Name = "Energy", Kind = ActivityKind.Scale, StartDate = Today,
            Options = [new ActivityOption { Label = "Low", Score = 1 }, new ActivityOption { Label = "High", Score = 2 }],
        });
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, energy.Id));

        Assert.Equal("☺ Scale / options", cut.Find("[data-testid=activity-kind]").TextContent);
        Assert.Equal(2, cut.FindAll(".option-edit").Count);

        cut.Find("[aria-label='Remove option Low']").Click();
        cut.Find("[data-testid=activity-form]").Submit();

        var saved = Tracker.GetActivity(energy.Id)!;
        Assert.Equal(ActivityKind.Scale, saved.Kind);
        Assert.Equal("High", Assert.Single(saved.Options).Label);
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
}
