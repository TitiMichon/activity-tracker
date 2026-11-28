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
        Assert.Equal("activities/new?tracker=true", track.Find("[data-testid=new-tracker]").GetAttribute("href"));
    }

    [Fact]
    public void Mood_template_creates_a_tracker()
    {
        var cut = Render<TrackPage>();
        Assert.NotNull(cut.Find("[data-testid=no-trackers]"));

        cut.Find("[data-testid=template-mood]").Click();

        var mood = Assert.Single(Tracker.Activities);
        Assert.True(mood.IsTracker);
        Assert.EndsWith($"/activities/{mood.Id}", Nav.Uri);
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

        Nav.NavigateTo($"activities/{water.Id}");
        Render<ActivityEditorPage>(p => p.Add(x => x.Id, water.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri + "track", Nav.Uri);

        Nav.NavigateTo($"activities/{water.Id}?from=today");
        Render<ActivityEditorPage>(p => p.Add(x => x.Id, water.Id)).Find("form").Submit();
        Assert.Equal(Nav.BaseUri, Nav.Uri);
    }
}
