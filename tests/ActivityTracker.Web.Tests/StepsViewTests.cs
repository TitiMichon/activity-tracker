using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Steps tracker (#193): a special template, fed by the phone's step counter, with two goals.</summary>
public class StepsViewTests : WebTestBase
{
    private static readonly DateTimeOffset Boot = new(2026, 11, 16, 7, 0, 0, TimeSpan.Zero);

    private Activity Steps() => Add(ActivityTemplates.Create("steps", Today));

    [Fact]
    public void The_template_is_offered_only_with_a_step_counter_and_until_added()
    {
        Assert.Empty(Render<ActivitiesPage>().FindAll("[data-testid=template-steps]")); // the web app: none

        StepCounter.IsSupported = true;
        StepCounter.Reading = new StepReading(1000, Boot);
        var cut = Render<ActivitiesPage>();
        cut.Find("[data-testid=template-steps]").Click();

        var steps = Assert.Single(Tracker.Trackers(), t => t.IsSteps);
        Assert.Equal(1, StepCounter.Asked); // the phone asks to count steps
        Assert.EndsWith($"track/{steps.Id}", Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri);
        Assert.Empty(Render<ActivitiesPage>().FindAll("[data-testid=template-steps]"));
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
        Assert.True(Tracker.TrackerValueOn(steps, Today).IsEmpty); // counting starts now

        StepCounter.Reading = new StepReading(4200, Boot);
        await sync.SyncAsync();
        StepCounter.Reading = new StepReading(7240, Boot);
        await sync.SyncAsync();
        Assert.Equal(6240, Tracker.TrackerValueOn(steps, Today).Total);
        Assert.Single(Tracker.EntriesOn(Today, steps.Id));
    }

    [Fact]
    public void The_circle_rings_toward_the_second_goal_and_a_tap_reads_the_steps()
    {
        var steps = Steps();
        StepCounter.IsSupported = true;
        StepCounter.Allows = false;
        var cut = Render<TrackerRow>();

        var circle = cut.Find(".tracker-circle");
        Assert.Contains("tiers", circle.ClassName);
        Assert.Equal("--p:0;--m:0.6", circle.GetAttribute("style"));

        circle.Click(); // not allowed: nothing counted, and a word on how to allow it
        Assert.Equal(1, StepCounter.Asked);
        Assert.True(Tracker.TrackerValueOn(steps, Today).IsEmpty);
        Assert.Contains("Physical activity", Services.GetRequiredService<UI.Services.ToastService>().Current?.Message);

        StepCounter.Allows = true;
        StepCounter.Reading = new StepReading(100, Boot);
        cut.Find(".tracker-circle").Click(); // allowed: the first reading
        Sync(Tracker.AddStepsAsync(steps.Id, 3000));
        circle = cut.Find(".tracker-circle");
        Assert.Contains("empty", circle.ClassName); // under the first goal: not filled yet
        Assert.Equal("--p:0.3;--m:0.6", circle.GetAttribute("style"));
        Assert.Equal("3k", circle.TextContent.Trim());
        Assert.Equal("Steps: 3000 of 6000, then 10000", circle.GetAttribute("aria-label"));

        Sync(Tracker.AddStepsAsync(steps.Id, 4240));
        circle = cut.Find(".tracker-circle");
        Assert.DoesNotContain("empty", circle.ClassName);
        Assert.StartsWith($"--fill:{steps.Color};", circle.GetAttribute("style"));
        Assert.Equal("7.2k", circle.TextContent.Trim());
        Assert.NotNull(cut.Find("[data-testid=tracker-goal-mark]"));

        Sync(Tracker.AddStepsAsync(steps.Id, 3500));
        Assert.Equal("10k", cut.Find(".tracker-circle").TextContent.Replace("★", "").Trim());
        Assert.NotNull(cut.Find("[data-testid=tracker-star-mark]"));
        Assert.Equal("Steps: 10740 of 6000, 10000 reached", cut.Find(".tracker-circle").GetAttribute("aria-label"));

        cut.Find(".tracker-circle").ContextMenu();
        Assert.Empty(cut.FindAll("[data-testid=tracker-plus]")); // steps come from the phone: no + and −
        Assert.NotNull(cut.Find("[data-testid=tracker-settings]"));
    }

    [Fact]
    public void The_editor_changes_both_goals()
    {
        var steps = Steps();
        var cut = Render<TrackerEditorPage>(p => p.Add(e => e.Id, steps.Id));

        cut.Find("[data-testid=tracker-amount]").Change("5000");
        cut.Find("[data-testid=tracker-stretch]").Change("8000");
        cut.Find("[data-testid=tracker-form]").Submit();

        Assert.Equal((5000d, 8000d), (Tracker.GetActivity(steps.Id)!.DailyGoal, Tracker.GetActivity(steps.Id)!.DailyStretchGoal));
        Assert.True(Tracker.GetActivity(steps.Id)!.IsSteps);
    }

    [Fact]
    public void Other_trackers_have_no_second_goal()
    {
        var water = Add(ActivityTemplates.Create("water", Today));
        var cut = Render<TrackerEditorPage>(p => p.Add(e => e.Id, water.Id));

        Assert.Empty(cut.FindAll("[data-testid=tracker-stretch]"));
        Assert.DoesNotContain("tiers", Render<TrackerRow>().Find(".tracker-circle").ClassName);
    }
}
