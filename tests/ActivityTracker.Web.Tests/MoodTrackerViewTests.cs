using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>A new app opens with the Mood tracker.</summary>
public class NewAppTests() : WebTestBase(newApp: true)
{
    [Fact]
    public void Today_shows_the_mood_tracker_and_a_tap_logs_the_first_level()
    {
        var cut = Render<TrackerRow>();

        var circle = cut.Find("[data-testid=tracker] .tracker-circle");
        Assert.Equal("Mood: nothing yet", circle.GetAttribute("aria-label"));

        circle.Click();

        circle = cut.Find("[data-testid=tracker] .tracker-circle");
        Assert.Equal("Mood: Awful", circle.GetAttribute("aria-label"));
        Assert.Contains("--fill:#3b82f6", circle.GetAttribute("style"));
        Assert.Empty(cut.FindAll(".tracker-icon")); // no emoji
    }

    [Fact]
    public void Today_still_invites_to_create_an_activity()
    {
        var cut = Render<Home>();

        Assert.Single(cut.FindAll("[data-testid=tracker]"));
        Assert.Contains("Create your first activity", cut.Find("[data-testid=no-activities]").TextContent);
    }

    [Fact]
    public void The_trackers_panel_lists_the_mood_tracker_and_activities_stay_empty()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("activities?view=trackers");
        var track = Render<ActivitiesPage>();
        Assert.Equal("Mood", Assert.Single(track.FindAll("[data-testid=tracker-block] .tb-name")).TextContent);

        Services.GetRequiredService<NavigationManager>().NavigateTo("activities");
        var activities = Render<ActivitiesPage>();
        Assert.Empty(activities.FindAll("[data-testid=activity-list]"));
    }
}

/// <summary>Mood levels have no emoji by default; one can be added per level.</summary>
public class MoodLevelViewTests : WebTestBase
{
    private Activity Mood() => AddTemplate("mood");

    [Fact]
    public void Log_panel_shows_the_level_labels_without_an_emoji()
    {
        var mood = Mood();
        mood.FindOption("great")!.Icon = "😄";
        Sync(Tracker.SaveActivityAsync(mood));

        var cut = Render<LogPanel>(p => p.Add(x => x.Activity, mood));

        var buttons = cut.FindAll(".option-btn");
        Assert.Equal(["Awful", "Bad", "Okay", "Good", "Great"], buttons.Select(b => b.GetAttribute("aria-label")));
        Assert.Equal(["😄"], cut.FindAll(".option-icon").Select(i => i.TextContent));
        Assert.Contains("--c:#3b82f6", buttons[0].GetAttribute("style"));
    }

    [Fact]
    public void Entry_editor_choices_have_no_emoji_and_the_default_icon_is_the_activity_logo()
    {
        var mood = Mood();
        var entry = Sync(Tracker.LogAsync(mood.Id, optionId: "good"));

        var cut = Render<EntryEditor>(p => p.Add(x => x.Entry, entry));

        Assert.Equal(5, cut.FindAll("[role=radio]").Count);
        Assert.Empty(cut.FindAll(".option-icon"));
        Assert.Contains($"empty = default {mood.Icon}", cut.Markup);
    }

    [Fact]
    public void Heatmap_cells_take_the_level_color()
    {
        var mood = Mood();
        Sync(Tracker.LogAsync(mood.Id, optionId: "great"));

        var cut = Render<HeatmapPanel>(p => p.Add(x => x.Activity, mood).Add(x => x.From, Today).Add(x => x.To, Today));

        Assert.Contains("Great", cut.Find(".hm-cell[data-level]").GetAttribute("title"));
        Assert.Contains("--c:#facc15", cut.Find(".hm-cell[data-level]").GetAttribute("style"));
    }

    [Fact]
    public void Mood_preset_in_the_editor_uses_the_calm_levels()
    {
        // Scale is no longer offered for new activities (#132): an older scale activity keeps its preset button.
        var energy = Add(new Activity { Name = "Energy", Kind = ActivityKind.Scale, StartDate = Today, Options = [new ActivityOption { Label = "Low" }] });
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, energy.Id));
        cut.FindAll("button").First(b => b.TextContent.Contains("Use mood preset")).Click();

        var icons = cut.FindAll("input[aria-label='Option icon']");
        Assert.Equal(5, icons.Count);
        Assert.All(icons, i => Assert.Equal("", i.GetAttribute("value") ?? ""));
        Assert.Equal(ActivityTemplates.MoodLevels.Select(l => l.Color), cut.FindAll("[aria-label='Option color']").Select(i => i.GetAttribute("style")!.Replace("--c:", "")));
    }

    [Fact]
    public void Today_shows_the_trackers_then_the_activities_then_the_to_dos()
    {
        Add(Check("Sport", Frequency.Daily));

        var order = RenderToday().FindAll("[data-testid=tracker-row], [data-testid=day-list], [data-testid=day-todo]")
            .Select(e => e.GetAttribute("data-testid"));

        Assert.Equal(["tracker-row", "day-list", "day-todo"], order); // #167
    }
}
