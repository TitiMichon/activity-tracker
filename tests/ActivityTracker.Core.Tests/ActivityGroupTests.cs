using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Activity groups (#43): created, renamed, deleted, assigned, and used to split lists and filter entries.</summary>
public class ActivityGroupTests
{
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public ActivityGroupTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
        _sut.EnsureLoadedAsync().GetAwaiter().GetResult();
    }

    private async Task<TrackerService> ReloadAsync()
    {
        var reloaded = new TrackerService(_store, _time);
        await reloaded.EnsureLoadedAsync();
        return reloaded;
    }

    private async Task<Activity> AddAsync(string name, ActivityGroup? group = null, bool tracker = false)
    {
        var activity = Check(name);
        activity.GroupId = group?.Id;
        activity.IsTracker = tracker;
        await _sut.SaveActivityAsync(activity);
        return activity;
    }

    [Fact]
    public async Task Groups_are_added_in_name_order_and_kept_after_a_reload()
    {
        await _sut.AddGroupAsync(" Learning ");
        var health = await _sut.AddGroupAsync("Health");
        var run = await AddAsync("Run", health);

        var reloaded = await ReloadAsync();

        Assert.Equal(["Health", "Learning"], reloaded.Groups.Select(g => g.Name));
        Assert.Equal(health.Id, reloaded.GetActivity(run.Id)!.GroupId);
        Assert.Equal("Health", reloaded.GroupOf(reloaded.GetActivity(run.Id)!)!.Name);
    }

    [Fact]
    public async Task Adding_an_existing_name_returns_that_group()
    {
        var health = await _sut.AddGroupAsync("Health");

        var again = await _sut.AddGroupAsync("health");

        Assert.Same(health, again);
        Assert.Single(_sut.Groups);
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.AddGroupAsync("  "));
    }

    [Fact]
    public async Task A_group_is_renamed_but_not_to_an_empty_or_taken_name()
    {
        var health = await _sut.AddGroupAsync("Health");
        await _sut.AddGroupAsync("Home");

        await _sut.RenameGroupAsync(health.Id, " Sport ");
        await _sut.RenameGroupAsync(health.Id, "SPORT"); // its own name, other case

        Assert.Equal("SPORT", _sut.GetGroup(health.Id)!.Name);
        var taken = await Assert.ThrowsAsync<ArgumentException>(() => _sut.RenameGroupAsync(health.Id, "home"));
        Assert.StartsWith("There is already a group named home.", taken.Message);
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.RenameGroupAsync(health.Id, ""));
        Assert.Equal("SPORT", (await ReloadAsync()).GetGroup(health.Id)!.Name);
    }

    [Fact]
    public async Task Deleting_a_group_keeps_its_activities_without_group()
    {
        var health = await _sut.AddGroupAsync("Health");
        var run = await AddAsync("Run", health);
        await _sut.LogAsync(run.Id);

        await _sut.DeleteGroupAsync(health.Id);

        var reloaded = await ReloadAsync();
        Assert.Empty(reloaded.Groups);
        Assert.Null(reloaded.GetActivity(run.Id)!.GroupId);
        Assert.Single(reloaded.Entries);
    }

    [Fact]
    public async Task Saving_an_activity_with_a_deleted_group_leaves_it_ungrouped()
    {
        var health = await _sut.AddGroupAsync("Health");
        await _sut.DeleteGroupAsync(health.Id);

        var run = await AddAsync("Run", health);

        Assert.Null(run.GroupId);
    }

    [Fact]
    public async Task Folding_is_kept()
    {
        var health = await _sut.AddGroupAsync("Health");

        await _sut.SetGroupFoldedAsync(health.Id, true);

        Assert.True((await ReloadAsync()).GetGroup(health.Id)!.Folded);
    }

    [Fact]
    public async Task Sections_list_the_groups_in_name_order_then_the_ungrouped_activities()
    {
        var learning = await _sut.AddGroupAsync("Learning");
        var health = await _sut.AddGroupAsync("Health");
        await _sut.AddGroupAsync("Empty");
        await AddAsync("Guitar", learning);
        await AddAsync("Cook");
        await AddAsync("Run", health);
        await AddAsync("Swim", health);
        var lost = Check("Lost");
        lost.GroupId = Guid.NewGuid(); // a group missing from an edited backup
        var activities = _sut.Activities.Append(lost).ToList();

        var sections = ActivityGroups.Sections(activities, _sut.Groups);

        Assert.Equal(["Health", "Learning", null], sections.Select(s => s.Group?.Name));
        Assert.Equal(["Run", "Swim"], sections[0].Activities.Select(a => a.Name));
        Assert.Equal(["Cook", "Lost"], sections[2].Activities.Select(a => a.Name));
    }

    [Fact]
    public async Task Without_groups_there_is_one_section_of_everything()
    {
        await AddAsync("Run");

        var section = Assert.Single(ActivityGroups.Sections(_sut.Activities, _sut.Groups));

        Assert.Null(section.Group);
        Assert.Empty(ActivityGroups.Sections([], _sut.Groups));
    }

    [Fact]
    public async Task Moving_an_activity_stays_inside_its_group_and_list()
    {
        var health = await _sut.AddGroupAsync("Health");
        var run = await AddAsync("Run", health);
        await AddAsync("Cook");
        await AddAsync("Water", health, tracker: true);
        var swim = await AddAsync("Swim", health);

        await _sut.MoveActivityAsync(swim.Id, -1);

        var section = ActivityGroups.Sections(_sut.Activities.Where(a => !a.IsTracker), _sut.Groups)[0];
        Assert.Equal(["Swim", "Run"], section.Activities.Select(a => a.Name));
        Assert.Equal(["Swim", "Cook", "Water", "Run"], _sut.Activities.Select(a => a.Name)); // past Cook (ungrouped) and Water (a tracker)

        await _sut.MoveActivityAsync(swim.Id, -1); // already first of its group
        await _sut.MoveActivityAsync(run.Id, 1); // already last
        Assert.Equal(["Swim", "Cook", "Water", "Run"], _sut.Activities.Select(a => a.Name));
    }

    [Fact]
    public async Task Group_entries_and_summary_count_its_activities_only()
    {
        var health = await _sut.AddGroupAsync("Health");
        var run = await AddAsync("Run", health);
        var swim = await AddAsync("Swim", health);
        var cook = await AddAsync("Cook");
        await _sut.SaveEntryAsync(On(run, Monday));
        await _sut.SaveEntryAsync(On(swim, Monday.AddDays(6)));
        await _sut.SaveEntryAsync(On(swim, Monday.AddDays(-1))); // last week
        await _sut.SaveEntryAsync(On(cook, Monday));

        Assert.Equal(3, ActivityGroups.EntriesOf(_sut.Entries, _sut.Activities, health.Id).Count());
        var members = ActivityGroups.Members(_sut.Activities, health.Id);
        Assert.Equal(["Run", "Swim"], members.Select(a => a.Name));
        Assert.Equal("2 activities · 2 this week", ActivityGroups.Summary(members.ToList(), _sut.Entries, Monday, DayOfWeek.Monday));
        Assert.Equal("1 activity · 1 this week", ActivityGroups.Summary([cook], _sut.Entries, Monday, DayOfWeek.Monday));
    }

    [Fact]
    public void Group_filter_keys_round_trip()
    {
        var id = Guid.NewGuid();

        Assert.Equal(id, ActivityGroups.ParseKey(ActivityGroups.Key(id)));
        Assert.Null(ActivityGroups.ParseKey(id.ToString()));
        Assert.Null(ActivityGroups.ParseKey("tasks"));
        Assert.Null(ActivityGroups.ParseKey("group-nope"));
        Assert.Null(ActivityGroups.ParseKey(null));
    }

    [Fact]
    public void Groups_are_optional_in_saved_data()
    {
        var json = """{"schemaVersion":2,"activities":[{"name":"Run","icon":"🏃","color":"#22c55e"}],"groups":null}""";

        var data = TrackerJson.Deserialize(json);

        Assert.Empty(data.Groups);
        Assert.Null(data.Activities[0].GroupId);
        Assert.Equal(2, TrackerData.CurrentSchemaVersion); // optional fields: no schema change
    }

    [Fact]
    public void Group_names_are_validated()
    {
        var groups = new[] { new ActivityGroup { Name = "Health" } };

        Assert.Equal("A group needs a name.", ActivityGroups.Validate(" ", groups));
        Assert.Equal("There is already a group named health.", ActivityGroups.Validate(" health ", groups));
        Assert.Null(ActivityGroups.Validate("Health", groups, groups[0].Id));
        Assert.Null(ActivityGroups.Validate("Home", groups));
    }
}
