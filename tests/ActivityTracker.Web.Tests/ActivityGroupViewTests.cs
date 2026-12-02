using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Activity groups (#43): the calendar filters and the heatmap. The list and the editor no longer show groups (#124).</summary>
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
    public void The_heatmap_has_a_chip_per_group()
    {
        var health = Sync(Tracker.AddGroupAsync("Health"));
        var run = InGroup("Run", health);
        var swim = InGroup("Swim", health);
        var cook = InGroup("Cook", null);
        Sync(Tracker.LogAsync(run.Id, at: Today.ToDateTime(new TimeOnly(8, 0))));
        Sync(Tracker.LogAsync(swim.Id, at: Today.AddDays(-1).ToDateTime(new TimeOnly(18, 0))));
        Sync(Tracker.LogAsync(cook.Id, at: Today.AddDays(-2).ToDateTime(new TimeOnly(12, 0))));
        Nav.NavigateTo("activities?view=stats");
        var cut = Render<ActivitiesPage>();

        cut.Find("[data-testid=group-chip]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Health", cut.Find("[data-testid=heatmap-panel] h2").TextContent));
        Assert.Contains("active", cut.Find("[data-testid=group-chip]").ClassList);
        Assert.DoesNotContain("active", cut.Find("[data-testid=all-chip]").ClassList);
        Assert.Equal("2", cut.Find("[data-testid=stat-active-days]").TextContent);

        cut.Find(".heatmap-cells .hm-cell.l4").Click();
        Assert.Contains($"activity=group-{health.Id}", Nav.Uri);
        Assert.Contains("day=", Nav.Uri); // the day panel (#115)

        Nav.NavigateTo($"activities?view=stats&grid=hours&activity=group-{health.Id}");
        cut.WaitForAssertion(() => Assert.Equal("2", cut.Find("[data-testid=week-hour-panel] [data-testid=stat-timed-entries]").TextContent));
        Assert.Equal("Health", cut.Find("[data-testid=week-hour-panel] h2").TextContent);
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
