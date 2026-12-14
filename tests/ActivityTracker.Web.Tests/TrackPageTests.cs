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

        Nav.NavigateTo("activities?view=trackers");
        var track = Render<ActivitiesPage>();
        Assert.Equal("Water", Assert.Single(track.FindAll("[data-testid=tracker-block] .tb-name")).TextContent);
        Assert.Equal("track/new?from=blocks", track.Find("[data-testid=tracker-block-add]").GetAttribute("href"));
        Assert.Equal($"track/{water.Id}?from=blocks", track.Find("[data-testid=tracker-block-edit]").GetAttribute("href"));

        Nav.NavigateTo("activities");
        var activities = Render<ActivitiesPage>();
        Assert.Equal("Sport", Assert.Single(activities.FindAll("[data-testid=activity-list] strong")).TextContent);
    }

    [Fact]
    public void No_helper_text_and_no_templates_only_the_add_block()
    {
        Nav.NavigateTo("activities?view=trackers");
        var cut = Render<ActivitiesPage>().Find("[data-testid=tracker-blocks]");

        Assert.Empty(cut.QuerySelectorAll("p"));
        Assert.Empty(cut.QuerySelectorAll("[data-testid^=template-]"));
        Assert.Empty(cut.QuerySelectorAll("[data-testid=tracker-block]"));
        Assert.NotNull(cut.QuerySelector("[data-testid=tracker-block-add]"));
    }

    [Fact]
    public void Saving_a_tracker_returns_to_the_trackers_unless_opened_from_today_or_the_activities()
    {
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);

        Nav.NavigateTo($"track/{water.Id}");
        Render<TrackerEditorPage>(p => p.Add(x => x.Id, water.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri + "activities?view=trackers", Nav.Uri);

        Nav.NavigateTo($"track/{water.Id}?from=today");
        Render<TrackerEditorPage>(p => p.Add(x => x.Id, water.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri, Nav.Uri);

        Nav.NavigateTo($"track/{water.Id}?from=blocks");
        Render<TrackerEditorPage>(p => p.Add(x => x.Id, water.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri + "activities?view=trackers", Nav.Uri);

        // Made from the activities' list (#339), it goes back there.
        Nav.NavigateTo("track/new?from=activities");
        var editor = Render<TrackerEditorPage>();
        editor.Find("[data-testid=tracker-name]").Input("Coffee");
        editor.Find("form").Submit();
        Assert.Equal(Nav.BaseUri + "activities", Nav.Uri);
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
    public void Inactive_trackers_leave_today_and_are_faded_at_the_end_of_the_trackers()
    {
        var mood = Check("Mood");
        mood.IsTracker = true;
        Add(mood);
        var water = Check("Water");
        water.IsTracker = true;
        Add(water);

        Nav.NavigateTo($"track/{mood.Id}");
        var editor = Render<TrackerEditorPage>(p => p.Add(x => x.Id, mood.Id));
        Assert.False(editor.Find("[data-testid=tracker-paused]").HasAttribute("checked"));
        editor.Find("[data-testid=tracker-paused]").Change(true);
        editor.Find("form").Submit();

        Assert.Equal(["Water"], Tracker.Trackers().Select(t => t.Name));
        Nav.NavigateTo("activities?view=trackers");
        var track = Render<ActivitiesPage>();
        Assert.Equal("Water", Assert.Single(track.FindAll("[data-testid=tracker-block] .tb-name")).TextContent);
        var inactive = Assert.Single(track.FindAll("[data-testid=tracker-block-inactive]"));
        Assert.Contains("inactive", inactive.ClassName);
        Assert.Equal("Mood, inactive", inactive.GetAttribute("aria-label"));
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
