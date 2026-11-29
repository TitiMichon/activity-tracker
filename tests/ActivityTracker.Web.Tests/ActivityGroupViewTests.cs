using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Activity groups (#43): sections of the lists, the editor's picker, group management and the calendar filters.</summary>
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
    public void Without_groups_the_activities_are_a_plain_list()
    {
        Add(Check("Run"));

        var cut = Render<ActivitiesPage>();

        Assert.Equal("Run", cut.Find("ul[data-testid=activity-list] strong").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=group-section]"));
        Assert.Contains("Group activities (Health, Learning, Home…)", cut.Find("[data-testid=group-manager]").TextContent);
    }

    [Fact]
    public void Activities_are_listed_by_group_and_fold()
    {
        var health = Sync(Tracker.AddGroupAsync("Health"));
        var learning = Sync(Tracker.AddGroupAsync("Learning"));
        InGroup("Run", health);
        InGroup("Guitar", learning);
        InGroup("Cook", null);
        InGroup("Water", health, tracker: true);
        Sync(Tracker.LogAsync(Tracker.Activities[0].Id));

        var cut = Render<ActivitiesPage>();

        Assert.Equal(["Health", "Learning", "No group"], cut.FindAll("[data-testid=group-head] .group-name").Select(h => h.TextContent));
        var sections = cut.FindAll("[data-testid=group-section]");
        Assert.Equal(["Run"], sections[0].QuerySelectorAll("li strong").Select(s => s.TextContent)); // Water is a tracker
        Assert.Equal("1 activity · 1 this week", sections[0].QuerySelector("[data-testid=group-summary]")!.TextContent);

        cut.FindAll("[data-testid=group-head]")[0].Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=group-section]")[0].QuerySelectorAll("li")));
        Assert.Equal("false", cut.FindAll("[data-testid=group-head]")[0].GetAttribute("aria-expanded"));
        Assert.True(Tracker.GetGroup(health.Id)!.Folded);
        Assert.Contains("Guitar", cut.FindAll("[data-testid=group-section]")[1].TextContent);

        cut.FindAll("[data-testid=group-head]")[2].Click(); // "No group" folds too, for this visit
        cut.WaitForAssertion(() => Assert.DoesNotContain("Cook", cut.Find("[data-testid=activity-list]").TextContent));
    }

    [Fact]
    public void Trackers_are_listed_by_group_on_the_track_page()
    {
        var health = Sync(Tracker.AddGroupAsync("Health"));
        InGroup("Water", health, tracker: true);
        InGroup("Mood", null, tracker: true);

        var cut = Render<TrackPage>();

        Assert.Equal(["Health", "No group"], cut.FindAll("[data-testid=tracker-list] .group-name").Select(h => h.TextContent));
    }

    [Fact]
    public void The_editor_assigns_an_existing_group()
    {
        Sync(Tracker.AddGroupAsync("Health"));
        var learning = Sync(Tracker.AddGroupAsync("Learning"));
        var run = Add(Check("Run"));
        var cut = Render<ActivityEditorPage>(p => p.Add(x => x.Id, run.Id));
        Assert.Equal("", cut.Find("[data-testid=activity-group]").GetAttribute("value"));
        Assert.Equal(["No group", "Health", "Learning", "+ New group…"], cut.FindAll("[data-testid=activity-group] option").Select(o => o.TextContent));

        cut.Find("[data-testid=activity-group]").Change(learning.Id.ToString());
        cut.Find("[data-testid=activity-form]").Submit();

        Assert.Equal(learning.Id, Tracker.GetActivity(run.Id)!.GroupId);
    }

    [Fact]
    public void The_editor_creates_a_new_group_on_save()
    {
        var cut = Render<ActivityEditorPage>();
        cut.Find("[data-testid=activity-name]").Input("Guitar");

        cut.Find("[data-testid=activity-group]").Change("new");
        cut.Find("[data-testid=activity-form]").Submit();
        Assert.Contains("Name the new group", cut.Find("[data-testid=activity-errors]").TextContent);
        Assert.Empty(Tracker.Groups);

        cut.Find("[data-testid=activity-new-group]").Input(" Learning ");
        cut.Find("[data-testid=activity-form]").Submit();

        var group = Assert.Single(Tracker.Groups);
        Assert.Equal("Learning", group.Name);
        Assert.Equal(group.Id, Assert.Single(Tracker.Activities).GroupId);
    }

    [Fact]
    public void Cancelling_a_new_group_leaves_no_group()
    {
        var cut = Render<ActivityEditorPage>();

        cut.Find("[data-testid=activity-group]").Change("new");
        cut.Find("[data-testid=activity-new-group]").Input("Health");
        cut.Find("[data-testid=activity-group]").Change("");

        Assert.Empty(cut.FindAll("[data-testid=activity-new-group]"));
        Assert.Empty(Tracker.Groups);
    }

    [Fact]
    public void Groups_are_added_renamed_and_deleted_keeping_their_activities()
    {
        var cut = Render<ActivitiesPage>();

        cut.Find("[data-testid=group-add-input]").Input("Helth");
        cut.Find("[data-testid=group-manager] > form").Submit();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=group-item]")));
        var group = Assert.Single(Tracker.Groups);
        InGroup("Run", group);
        cut.Render();
        Assert.Contains("1 activity", cut.Find("[data-testid=group-item]").TextContent);

        cut.Find("[data-testid=group-rename]").Click();
        cut.Find("[data-testid=group-rename-input]").Input("Health");
        cut.Find("[data-testid=group-item] form").Submit();
        cut.WaitForAssertion(() => Assert.Contains("Health", cut.Find("[data-testid=group-item] strong").TextContent));
        Assert.Equal("Health", Tracker.GetGroup(group.Id)!.Name);
        Assert.Equal(["Health"], cut.FindAll("[data-testid=group-head] .group-name").Select(h => h.TextContent));

        var delete = cut.FindAll("[data-testid=group-item] button").Single(b => b.TextContent.Trim() == "Delete");
        delete.Click();
        cut.FindAll("[data-testid=group-item] button").Single(b => b.TextContent.Contains("Activities stay")).Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=group-item]")));
        Assert.Empty(Tracker.Groups);
        Assert.Null(Assert.Single(Tracker.Activities).GroupId);
        Assert.Equal("Run", cut.Find("ul[data-testid=activity-list] strong").TextContent);
    }

    [Fact]
    public void Renaming_to_a_taken_name_shows_why()
    {
        var health = Sync(Tracker.AddGroupAsync("Health"));
        Sync(Tracker.AddGroupAsync("Home"));
        var cut = Render<ActivitiesPage>();

        cut.Find($"[aria-label='Rename {health.Name}']").Click();
        cut.Find("[data-testid=group-rename-input]").Input("home");
        cut.Find("[data-testid=group-item] form").Submit();

        Assert.Equal("There is already a group named home.", cut.Find("[data-testid=group-error]").TextContent);
        Assert.Equal("Health", Tracker.GetGroup(health.Id)!.Name);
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
        Nav.NavigateTo("calendar?view=day");
        var cut = Render<CalendarPage>();
        Assert.Equal(["Groups", "Health", "No group"], cut.FindAll("[data-testid=calendar-filter] optgroup").Select(g => g.GetAttribute("label")));

        cut.Find("[data-testid=calendar-filter]").Change(ActivityGroups.Key(health.Id));

        Assert.Contains($"activity=group-{health.Id}", Nav.Uri);
        cut.WaitForAssertion(() => Assert.DoesNotContain("Cook", cut.Find("[data-testid=entry-list]").TextContent));
        var list = cut.Find("[data-testid=entry-list]").TextContent;
        Assert.Contains("Run", list);
        Assert.DoesNotContain("Weight", list); // hidden from the calendar, unless picked on its own
        Assert.Equal(ActivityGroups.Key(health.Id), cut.Find("[data-testid=calendar-filter]").GetAttribute("value"));

        cut.FindAll(".nav-buttons button")[2].Click(); // next day keeps the group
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
        Nav.NavigateTo("calendar?view=heatmap");
        var cut = Render<CalendarPage>();

        cut.Find("[data-testid=group-chip]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Health", cut.Find("[data-testid=heatmap-panel] h2").TextContent));
        Assert.Contains("active", cut.Find("[data-testid=group-chip]").ClassList);
        Assert.DoesNotContain("active", cut.FindAll(".chips .chip").Single(c => c.TextContent.Trim() == "All").ClassList);
        Assert.Equal("2", cut.Find("[data-testid=stat-active-days]").TextContent);

        cut.Find(".heatmap-cells .hm-cell.l4").Click();
        Assert.Contains($"activity=group-{health.Id}", Nav.Uri);
        Assert.Contains("view=day", Nav.Uri);

        Nav.NavigateTo($"calendar?view=heatmap&grid=hours&activity=group-{health.Id}");
        cut.WaitForAssertion(() => Assert.Equal("2", cut.Find("[data-testid=week-hour-panel] [data-testid=stat-timed-entries]").TextContent));
        Assert.Equal("Health", cut.Find("[data-testid=week-hour-panel] h2").TextContent);
    }

    [Fact]
    public void A_deleted_group_in_the_url_shows_everything()
    {
        var health = Sync(Tracker.AddGroupAsync("Health"));
        Sync(Tracker.LogAsync(InGroup("Cook", null).Id));
        Sync(Tracker.DeleteGroupAsync(health.Id));
        Nav.NavigateTo($"calendar?view=day&activity=group-{health.Id}");

        var cut = Render<CalendarPage>();

        Assert.Contains("Cook", cut.Find("[data-testid=entry-list]").TextContent);
    }
}
