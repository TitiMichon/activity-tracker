using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Activity groups (#43): the calendar filters. The list, the editor (#124) and the heatmaps (#125) no longer show groups.</summary>
public class ActivityGroupViewTests : WebTestBase
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private Activity InGroup(string name, ActivityGroup? group, bool tracker = false)
    {
        var activity = Check(name);
        activity.GroupId = group?.Id;
        activity.IsTracker = tracker;
        return Add(activity);
    }

    [Fact]
    public void The_calendar_filters_by_group()
    {
        var health = Sync(Tracker.AddGroupAsync("Health"));
        var run = InGroup("Run", health);
        var hidden = InGroup("Weight", health);
        hidden.HideFromCalendar = true;
        Sync(Tracker.SaveActivityAsync(hidden));
        var cook = InGroup("Cook", null);
        Sync(Tracker.LogAsync(run.Id));
        Sync(Tracker.LogAsync(hidden.Id));
        Sync(Tracker.LogAsync(cook.Id));
        Nav.NavigateTo("calendar?view=week");
        var cut = Render<CalendarPage>();
        Assert.Equal(["Groups", "Health", "No group"], cut.FindAll("[data-testid=calendar-filter] optgroup").Select(g => g.GetAttribute("label")));

        cut.Find("[data-testid=calendar-filter]").Change(ActivityGroups.Key(health.Id));

        Assert.Contains($"activity=group-{health.Id}", Nav.Uri);
        cut.WaitForAssertion(() => Assert.DoesNotContain("Cook", cut.Find("[data-testid=week-view]").TextContent));
        var list = cut.Find("[data-testid=week-view]").TextContent;
        Assert.Contains("Run", list);
        Assert.DoesNotContain("Weight", list); // hidden from the calendar, unless picked on its own
        Assert.Equal(ActivityGroups.Key(health.Id), cut.Find("[data-testid=calendar-filter]").GetAttribute("value"));

        cut.FindAll(".nav-buttons button")[2].Click(); // next week keeps the group
        Assert.Contains($"activity=group-{health.Id}", Nav.Uri);
    }

    [Fact]
    public void A_deleted_group_in_the_url_shows_everything()
    {
        var health = Sync(Tracker.AddGroupAsync("Health"));
        Sync(Tracker.LogAsync(InGroup("Cook", null).Id));
        Sync(Tracker.DeleteGroupAsync(health.Id));
        Nav.NavigateTo($"calendar?view=week&activity=group-{health.Id}");

        var cut = Render<CalendarPage>();

        Assert.Contains("Cook", cut.Find("[data-testid=week-view]").TextContent);
    }
}
