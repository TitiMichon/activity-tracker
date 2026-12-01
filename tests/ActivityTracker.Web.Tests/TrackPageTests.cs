using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

public class TrackPageTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void Trackers_and_activities_are_listed_on_their_own_page()
    {
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);
        Add(Check("Sport"));

        var track = Render<TrackPage>();
        var activities = Render<ActivitiesPage>();

        Assert.Equal("Water", Assert.Single(track.FindAll("[data-testid=tracker-list] strong")).TextContent);
        Assert.Equal("Sport", Assert.Single(activities.FindAll("[data-testid=activity-list] strong")).TextContent);
        Assert.Equal("track/new", track.Find("[data-testid=new-tracker]").GetAttribute("href"));
        Assert.Equal($"track/{water.Id}", track.Find("[data-testid=tracker-list] .activity-info").GetAttribute("href"));
    }

    [Fact]
    public void Mood_template_creates_a_tracker()
    {
        var cut = Render<TrackPage>();
        Assert.NotNull(cut.Find("[data-testid=no-trackers]"));

        cut.Find("[data-testid=template-mood]").Click();

        var mood = Assert.Single(Tracker.Activities);
        Assert.True(mood.IsTracker);
        Assert.EndsWith($"/track/{mood.Id}", Nav.Uri);
        Assert.Empty(cut.FindAll("[data-testid=template-sport]")); // on the Activities page
    }

    [Fact]
    public void Reordering_trackers_ignores_the_activities_in_between()
    {
        foreach (var name in new[] { "Mood", "Sport", "Water" })
        {
            var a = Check(name);
            a.IsTracker = name != "Sport";
            Add(a);
        }

        var cut = Render<TrackPage>();
        cut.Find("[aria-label='Move Water up']").Click();

        Assert.Equal(["Water", "Mood"], Tracker.Trackers().Select(a => a.Name));
    }

    [Fact]
    public void Saving_a_tracker_returns_to_track_unless_opened_from_today()
    {
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);

        Nav.NavigateTo($"track/{water.Id}");
        Render<TrackerEditorPage>(p => p.Add(x => x.Id, water.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri + "track", Nav.Uri);

        Nav.NavigateTo($"track/{water.Id}?from=today");
        Render<TrackerEditorPage>(p => p.Add(x => x.Id, water.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri, Nav.Uri);
    }

    [Fact]
    public void Old_links_to_a_tracker_in_the_activity_editor_open_the_tracker_editor()
    {
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);

        Nav.NavigateTo($"activities/{water.Id}?from=today");
        Render<ActivityEditorPage>(p => p.Add(x => x.Id, water.Id));
        Assert.Equal(Nav.BaseUri + $"track/{water.Id}?from=today", Nav.Uri);

        Nav.NavigateTo("activities/new?tracker=true&from=today");
        var cut = Render<ActivityEditorPage>();
        Assert.Equal(Nav.BaseUri + "track/new?from=today", Nav.Uri);
        Assert.DoesNotContain("not found", cut.Markup);
    }

    [Fact]
    public void An_activity_opened_in_the_tracker_editor_goes_to_the_activity_editor()
    {
        var sport = Add(Check("Sport"));

        Nav.NavigateTo($"track/{sport.Id}");
        Render<TrackerEditorPage>(p => p.Add(x => x.Id, sport.Id));

        Assert.Equal(Nav.BaseUri + $"activities/{sport.Id}", Nav.Uri);
    }

    [Fact]
    public void The_activity_editor_has_no_tracker_checkbox_and_creates_activities()
    {
        var cut = Render<ActivityEditorPage>();

        Assert.Empty(cut.FindAll("[data-testid=activity-is-tracker]"));
        cut.Find("[data-testid=activity-name]").Input("Sport");
        cut.Find("form").Submit();

        Assert.False(Assert.Single(Tracker.Activities).IsTracker);
    }

    [Fact]
    public void Inactive_trackers_leave_today_and_are_faded_at_the_end_of_track()
    {
        var mood = Check("Mood");
        mood.IsTracker = true;
        Add(mood);
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);

        Nav.NavigateTo($"track/{mood.Id}");
        var editor = Render<TrackerEditorPage>(p => p.Add(x => x.Id, mood.Id));
        Assert.True(editor.Find("[data-testid=tracker-active]").HasAttribute("checked"));
        editor.Find("[data-testid=tracker-active]").Change(false);
        editor.Find("form").Submit();

        Assert.Equal(["Water"], Tracker.Trackers().Select(t => t.Name));
        var track = Render<TrackPage>();
        Assert.Equal("Water", Assert.Single(track.FindAll("[data-testid=tracker-list] strong")).TextContent);
        var inactive = Assert.Single(track.FindAll("[data-testid=inactive-trackers] .activity-row"));
        Assert.Contains("archived", inactive.ClassName);
        Assert.Contains("inactive", inactive.TextContent);
        Assert.DoesNotContain(Render<TrackerRow>().FindAll("[data-testid=tracker]"), t => t.TextContent.Contains("Mood"));
    }

    [Fact]
    public void The_tracker_editor_has_no_archive_button()
    {
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);

        var cut = Render<TrackerEditorPage>(p => p.Add(x => x.Id, water.Id));

        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Contains("Archive"));
    }
}
