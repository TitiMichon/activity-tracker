using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

public class MoodTrackerTests
{
    private const string MoodId = "11111111-1111-1111-1111-111111111111";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));

    public MoodTrackerTests() => _time.SetLocalTimeZone(TimeZoneInfo.Utc);

    /// <summary>A Mood made from the v1.2 template, as saved by v1.2: emoji, red to green, not a tracker.</summary>
    private static string V12Backup(string greatColor = "#16a34a", string greatIcon = "😄", int schemaVersion = 2) => $$"""
        {
          "schemaVersion": {{schemaVersion}},
          "settings": { "firstDayOfWeek": "Monday" },
          "activities": [
            {
              "id": "{{MoodId}}", "name": "Mood", "icon": "🙂", "color": "#14b8a6", "kind": "Scale", "startDate": "2026-10-01",
              "schedule": { "frequency": "Daily" },
              "options": [
                { "id": "awful", "label": "Awful", "icon": "😫", "color": "#dc2626", "score": 1 },
                { "id": "bad", "label": "Bad", "icon": "😕", "color": "#f97316", "score": 2 },
                { "id": "ok", "label": "Okay", "icon": "😐", "color": "#eab308", "score": 3 },
                { "id": "good", "label": "Good", "icon": "🙂", "color": "#84cc16", "score": 4 },
                { "id": "great", "label": "Great", "icon": "{{greatIcon}}", "color": "{{greatColor}}", "score": 5 }
              ]
            },
            {
              "id": "22222222-2222-2222-2222-222222222222", "name": "Energy", "icon": "⚡", "color": "#f59e0b", "kind": "Scale", "startDate": "2026-10-01",
              "options": [
                { "id": "a1b2c3d4", "label": "Low", "icon": "😫", "color": "#dc2626", "score": 1 },
                { "id": "e5f6a7b8", "label": "High", "icon": "😄", "color": "#16a34a", "score": 2 }
              ]
            }
          ],
          "entries": [
            { "id": "33333333-3333-3333-3333-333333333333", "activityId": "{{MoodId}}", "timestamp": "2026-11-10T08:00:00", "optionId": "good" },
            { "id": "44444444-4444-4444-4444-444444444444", "activityId": "{{MoodId}}", "timestamp": "2026-11-11T08:00:00", "optionId": "bad", "color": "#123456", "icon": "🎉" }
          ]
          {{(schemaVersion >= 2 ? ""","tasks": []""" : "")}}
        }
        """;

    [Fact]
    public void Mood_template_is_a_tracker_from_blue_to_yellow_without_emoji()
    {
        var mood = ActivityTemplates.Create("mood", Monday);

        Assert.True(mood.IsTracker);
        Assert.All(mood.Options, o => Assert.Equal("", o.Icon));
        Assert.Equal(["awful", "bad", "ok", "good", "great"], mood.Options.Select(o => o.Id));
        Assert.Equal(mood.Options.OrderBy(o => o.Score).Select(o => o.Id), mood.Options.Select(o => o.Id));
        Assert.Equal("#3b82f6", mood.Options[0].Color); // blue: bad
        Assert.Equal("#facc15", mood.Options[^1].Color); // yellow: good
        Assert.Empty(ActivityValidator.Validate(mood));
    }

    [Fact]
    public async Task A_new_app_starts_with_the_mood_tracker_saved()
    {
        var store = new InMemoryTrackerStore();
        var sut = new TrackerService(store, _time);
        await sut.EnsureLoadedAsync();

        var mood = Assert.Single(sut.Trackers());
        Assert.Equal("Mood", mood.Name);
        Assert.Equal(Monday, mood.StartDate);
        Assert.All(mood.Options, o => Assert.Equal("", o.Icon));
        Assert.Equal(1, store.SaveCount);

        var reloaded = new TrackerService(store, _time);
        await reloaded.EnsureLoadedAsync();
        Assert.Equal(mood.Id, Assert.Single(reloaded.Activities).Id);
        Assert.Equal(1, store.SaveCount); // loading saved data writes nothing
    }

    [Fact]
    public async Task Loading_twice_at_once_creates_a_single_mood_tracker()
    {
        var store = new InMemoryTrackerStore();
        var sut = new TrackerService(store, _time);
        await Task.WhenAll(sut.EnsureLoadedAsync(), sut.EnsureLoadedAsync());

        var reloaded = new TrackerService(store, _time);
        await reloaded.EnsureLoadedAsync();
        Assert.Equal(Assert.Single(sut.Activities).Id, Assert.Single(reloaded.Activities).Id);
    }

    [Fact]
    public async Task Deleting_the_mood_tracker_keeps_it_deleted()
    {
        var store = new InMemoryTrackerStore();
        var sut = new TrackerService(store, _time);
        await sut.EnsureLoadedAsync();
        await sut.DeleteActivityAsync(sut.Activities[0].Id);

        var reloaded = new TrackerService(store, _time);
        await reloaded.EnsureLoadedAsync();
        Assert.Empty(reloaded.Activities);
    }

    [Fact]
    public void Existing_data_without_activities_gets_no_mood()
    {
        Assert.Empty(TrackerJson.Deserialize("""{"schemaVersion":2,"activities":[],"entries":[],"tasks":[]}""").Activities);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_mood_from_the_old_template_becomes_the_calm_tracker_and_keeps_its_history(int schemaVersion)
    {
        var data = TrackerJson.Deserialize(V12Backup(schemaVersion: schemaVersion));

        var mood = data.Activities.Single(a => a.Name == "Mood");
        Assert.True(mood.IsTracker);
        Assert.Equal("🙂", mood.Icon); // the activity keeps its logo
        Assert.All(mood.Options, o => Assert.Equal("", o.Icon));
        Assert.Equal(ActivityTemplates.MoodLevels.Select(l => l.Color), mood.Options.Select(o => o.Color));
        Assert.Equal(["Awful", "Bad", "Okay", "Good", "Great"], mood.Options.Select(o => o.Label));

        Assert.Equal(2, data.Entries.Count);
        var good = data.Entries.Single(e => e.OptionId == "good");
        Assert.Equal("#e0cd78", EntryAppearance.Color(mood, good)); // new level color
        var custom = data.Entries.Single(e => e.OptionId == "bad");
        Assert.Equal(("🎉", "#123456"), (EntryAppearance.Icon(mood, custom), EntryAppearance.Color(mood, custom)));
        Assert.Contains(TrackerUpgrades.MoodTracker, data.Upgrades);
    }

    [Fact]
    public void Levels_the_user_changed_are_kept()
    {
        var data = TrackerJson.Deserialize(V12Backup(greatColor: "#ff00ff", greatIcon: "🤩"));

        var great = data.Activities.Single(a => a.Name == "Mood").FindOption("great")!;
        Assert.Equal(("🤩", "#ff00ff"), (great.Icon, great.Color));
    }

    [Fact]
    public void Other_scale_activities_are_untouched()
    {
        var data = TrackerJson.Deserialize(V12Backup());

        var energy = data.Activities.Single(a => a.Name == "Energy");
        Assert.False(energy.IsTracker);
        Assert.Equal(["😫", "😄"], energy.Options.Select(o => o.Icon));
        Assert.Equal(["#dc2626", "#16a34a"], energy.Options.Select(o => o.Color));
    }

    [Fact]
    public void The_upgrade_runs_once_so_later_changes_stay()
    {
        var data = TrackerJson.Deserialize(V12Backup());
        var mood = data.Activities.Single(a => a.Name == "Mood");
        mood.IsTracker = false;
        mood.FindOption("great")!.Icon = "😄"; // an emoji added back by the user
        mood.FindOption("awful")!.Color = "#dc2626";

        var again = TrackerJson.Deserialize(TrackerJson.Serialize(data));

        var reloaded = again.Activities.Single(a => a.Name == "Mood");
        Assert.False(reloaded.IsTracker);
        Assert.Equal("😄", reloaded.FindOption("great")!.Icon);
        Assert.Equal("#dc2626", reloaded.FindOption("awful")!.Color);
        Assert.Equal([TrackerUpgrades.MoodTracker], again.Upgrades);
    }

    [Fact]
    public async Task Importing_an_old_backup_upgrades_its_mood()
    {
        var sut = new TrackerService(EmptyStore(), _time);
        await sut.EnsureLoadedAsync();
        await sut.ImportAsync(V12Backup());

        Assert.Equal(["Mood"], sut.Trackers().Select(a => a.Name));
        Assert.Contains("\"upgrades\"", sut.Export());
    }
}
