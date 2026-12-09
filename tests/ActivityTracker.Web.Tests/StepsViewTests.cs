using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Steps activity (#193, an activity since #198): a special template, fed by the phone's step counter.</summary>
public class StepsViewTests : WebTestBase
{
    private static readonly DateTimeOffset Boot = new(2026, 11, 16, 7, 0, 0, TimeSpan.Zero);

    private Activity Steps() => Add(ActivityTemplates.Create("steps", Today));

    [Fact]
    public void The_template_is_offered_only_with_a_step_counter_and_until_added()
    {
        var page = Render<ActivitiesPage>();
        Assert.Empty(page.FindAll("[data-testid=template-steps]")); // the web app: none
        Assert.DoesNotContain(page.FindAll(".chip"), c => c.TextContent.Contains("Steps"));

        StepCounter.IsSupported = true;
        StepCounter.Reading = new StepReading(1000, Boot);
        var cut = Render<ActivitiesPage>();
        cut.Find("[data-testid=template-steps]").Click();

        var steps = Assert.Single(Tracker.ActiveActivities, a => a.IsSteps);
        Assert.False(steps.IsTracker);
        Assert.Equal(1, StepCounter.Asked); // the phone asks to count steps
        Assert.EndsWith($"activities/{steps.Id}", Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri);
        Assert.Empty(Render<ActivitiesPage>().FindAll("[data-testid=template-steps]"));
        Assert.Empty(Render<TrackerRow>().FindAll("[data-testid=tracker]")); // not in the trackers' row
    }

    [Fact]
    public async Task Steps_walked_since_the_last_reading_go_to_today()
    {
        var steps = Steps();
        StepCounter.IsSupported = true;
        StepCounter.HasAccess = true;
        var sync = Services.GetRequiredService<UI.Services.StepSync>();

        StepCounter.Reading = new StepReading(1000, Boot);
        await sync.SyncAsync();
        Assert.Empty(Tracker.EntriesOn(Today, steps.Id)); // counting starts now

        StepCounter.Reading = new StepReading(4200, Boot);
        await sync.SyncAsync();
        StepCounter.Reading = new StepReading(7240, Boot);
        await sync.SyncAsync();
        Assert.Equal(6240, Tracker.TotalOn(steps, Today));
        Assert.Single(Tracker.EntriesOn(Today, steps.Id));
    }

    [Fact]
    public void Today_shows_a_bar_toward_the_target_then_the_best_and_a_tap_reads_the_steps()
    {
        var steps = Steps();
        StepCounter.IsSupported = true;
        StepCounter.Allows = false;
        var cut = Render<DayList>();

        var row = cut.Find("[data-testid=day-activity]");
        Assert.Empty(row.QuerySelectorAll("[data-testid=step-up]")); // the phone counts: no + nor −
        Assert.Equal("/ 6000 steps", cut.Find("[data-testid=steps-goal] .activity-goal-numbers").TextContent);
        Assert.Equal("0 steps", cut.Find("[data-testid=steps-total]").TextContent);

        cut.Find("[data-testid=steps-total]").Click(); // not allowed: nothing counted, and a word on how to allow it
        Assert.Equal(1, StepCounter.Asked);
        Assert.Contains("Physical activity", Services.GetRequiredService<UI.Services.ToastService>().Current?.Message);

        StepCounter.Allows = true;
        StepCounter.Reading = new StepReading(100, Boot);
        cut.Find("[data-testid=steps-total]").Click(); // allowed: the first reading
        Sync(Tracker.AddStepsAsync(steps.Id, 3000));
        Assert.Equal("50", cut.Find("[data-testid=steps-goal] [role=progressbar]").GetAttribute("aria-valuenow"));
        Assert.DoesNotContain("done", cut.Find("[data-testid=day-activity]").ClassName);

        Sync(Tracker.AddStepsAsync(steps.Id, 4240));
        Assert.Contains("done", cut.Find("[data-testid=day-activity]").ClassName);
        Assert.Equal("/ 10000 steps ✓", cut.Find("[data-testid=steps-goal] .activity-goal-numbers").TextContent);
        Assert.Equal("72", cut.Find("[data-testid=steps-goal] [role=progressbar]").GetAttribute("aria-valuenow"));
        Assert.Equal("7240 steps", cut.Find("[data-testid=steps-total]").TextContent);
    }

    [Fact]
    public void The_editor_changes_both_targets_and_has_no_step()
    {
        var steps = Steps();
        var cut = Render<ActivityEditorPage>(p => p.Add(e => e.Id, steps.Id));

        Assert.Empty(cut.FindAll("[data-testid=activity-step]"));
        cut.Find("[data-testid=goal-target]").Change("5000");
        cut.Find("[data-testid=goal-stretch]").Change("8000");
        cut.Find("[data-testid=activity-form]").Submit();

        var saved = Tracker.GetActivity(steps.Id)!;
        Assert.Equal((5000d, 8000d), (saved.Goal!.Target, saved.Goal.Stretch!.Value));
        Assert.True(saved.IsSteps);
    }

    [Fact]
    public void Other_activities_have_no_second_target()
    {
        var music = Add(ActivityTemplates.Create("music", Today));

        Assert.Empty(Render<ActivityEditorPage>(p => p.Add(e => e.Id, music.Id)).FindAll("[data-testid=goal-stretch]"));
    }

    [Fact]
    public void Steps_under_the_objective_show_once_in_the_day_panel()
    {
        // #241: the day's steps, and again "Planned" while under the objective.
        var steps = Steps();
        Sync(Tracker.AddStepsAsync(steps.Id, 3000));

        var cut = Render<DayPanel>(p => p.Add(d => d.Date, Today));

        Assert.Single(cut.FindAll("[data-testid=day-panel-activity]"));
        Assert.Empty(cut.FindAll("[data-testid=day-panel-planned]"));
    }
}
