using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The change history (#128): a point before each change, the last ones kept, undo.</summary>
public class RestorePointTests : WebTestBase
{
    private readonly MemoryKeyValueStorage _storage = new();

    public RestorePointTests()
    {
        Services.AddSingleton<IKeyValueStorage>(_storage); // the browser storage needs real JS
    }

    private RestorePointService History => Services.GetRequiredService<RestorePointService>();

    private RestorePointStore Points => Services.GetRequiredService<RestorePointStore>();

    private HistoryTrackerStore? _historyStore;

    /// <summary>A tracker saving through the history store, like the apps do.</summary>
    private (TrackerService Tracker, RestorePointStore Points) HistoryTracker(IKeyValueStorage storage)
    {
        var points = new RestorePointStore(storage);
        _historyStore = new HistoryTrackerStore(new KeyValueTrackerStore(storage), points, Time);
        var tracker = new TrackerService(_historyStore, Time);
        Sync(tracker.EnsureLoadedAsync());
        return (tracker, points);
    }

    /// <summary>The pages use the history tracker instead of the in-memory one.</summary>
    private (TrackerService Tracker, RestorePointStore Points) HistoryApp()
    {
        var (tracker, points) = HistoryTracker(_storage);
        Services.AddSingleton(tracker);
        Services.AddSingleton(points);
        Services.AddSingleton<ITrackerStore>(_historyStore!);
        return (tracker, points);
    }

[Fact]
    public async Task Each_change_keeps_the_data_as_it_was_before_it_named_by_what_changed()
    {
        var (tracker, points) = HistoryTracker(_storage);
        Assert.Empty(await points.ListAsync()); // a new app: nothing to go back to

        await tracker.SaveActivityAsync(Check("Sport"));
        Time.Advance(TimeSpan.FromMinutes(1));
        var sport = tracker.Activities.Single(a => a.Name == "Sport");
        await tracker.LogAsync(sport.Id);

        var list = await points.ListAsync();
        Assert.Equal(["Sport logged", "Sport added"], list.Select(RestorePoints.Title));
        Assert.All(list, p => Assert.Equal(RestorePointKind.Change, p.Kind));
        Assert.Equal(Time.GetLocalNow().DateTime, list[0].CreatedAt);
        var beforeLog = Core.Persistence.TrackerJson.Deserialize(await points.LoadAsync(list[0].Id));
        Assert.Contains(beforeLog.Activities, a => a.Name == "Sport");
        Assert.Empty(beforeLog.Entries);
    }

    [Fact]
    public async Task Opening_the_app_without_changes_makes_no_point()
    {
        var (tracker, points) = HistoryTracker(_storage);
        await tracker.SaveActivityAsync(Check("Sport"));
        var count = (await points.ListAsync()).Count;

        var (reopened, _) = HistoryTracker(_storage);

        Assert.Equal(count, (await points.ListAsync()).Count);
        Assert.Single(reopened.Activities, a => a.Name == "Sport");
    }

    [Fact]
    public async Task History_keeps_the_last_changes_and_leaves_no_orphan_data()
    {
        var (tracker, points) = HistoryTracker(_storage);
        for (var i = 0; i < 10; i++)
        {
            Time.Advance(TimeSpan.FromMinutes(1));
            await tracker.SaveActivityAsync(Check($"Activity {i}"));
        }

        var list = await points.ListAsync();
        Assert.Equal(RestorePoints.HistorySize, list.Count);
        Assert.Equal("Activity 9 added", RestorePoints.Title(list[0]));
        var dataKeys = _storage.Keys.Where(k => k.StartsWith(RestorePointStore.DataKeyPrefix)).ToHashSet();
        Assert.Equal(list.Select(p => RestorePointStore.DataKey(p.Id)).ToHashSet(), dataKeys);
    }

    [Fact]
    public async Task Points_of_an_older_version_go_as_new_changes_come()
    {
        var (tracker, points) = HistoryTracker(_storage);
        await tracker.SaveActivityAsync(Check("Sport"));
        var kinds = new[] { RestorePointKind.Daily, RestorePointKind.Manual, RestorePointKind.BeforeImport, RestorePointKind.Daily };
        for (var i = 0; i < kinds.Length; i++)
        {
            await points.AddAsync(tracker.Export() + new string(' ', i + 1), kinds[i], Time.GetLocalNow().DateTime.AddDays(i - 10));
        }

        Time.Advance(TimeSpan.FromHours(1));
        await tracker.SaveActivityAsync(Check("Yoga"));

        Assert.Equal(RestorePoints.HistorySize, (await points.ListAsync()).Count);
        Assert.Equal(RestorePoints.HistorySize, _storage.Keys.Count(k => k.StartsWith(RestorePointStore.DataKeyPrefix)));
    }

    [Fact]
    public async Task A_full_storage_makes_room_with_the_oldest_points()
    {
        var storage = new FullStorage(maxDataKeys: 2);
        var (tracker, points) = HistoryTracker(storage);
        await tracker.SaveActivityAsync(Check("First"));
        for (var i = 0; i < 4; i++)
        {
            Time.Advance(TimeSpan.FromMinutes(1));
            await tracker.SaveActivityAsync(Check($"Change {i}"));
        }

        var list = await points.ListAsync();
        Assert.Equal(2, list.Count);
        Assert.Equal(Time.GetLocalNow().DateTime, list[0].CreatedAt);
        Assert.Equal(4, tracker.Activities.Count(a => a.Name.StartsWith("Change"))); // the data itself is always saved
    }

    [Fact]
    public async Task Undo_goes_back_to_before_a_change_and_can_itself_be_undone()
    {
        var (tracker, points) = HistoryTracker(_storage);
        var history = new RestorePointService(tracker, points, _historyStore);
        await tracker.SaveActivityAsync(Check("Kept"));
        Time.Advance(TimeSpan.FromMinutes(1));
        await tracker.SaveActivityAsync(Check("Added later"));
        var change = (await points.ListAsync())[0];

        await history.UndoAsync(change.Id);

        Assert.Equal(["Kept"], tracker.Activities.Where(a => !a.IsTracker).Select(a => a.Name));
        var undo = (await points.ListAsync())[0];
        Assert.Equal("Undo", RestorePoints.Title(undo));
        await history.UndoAsync(undo.Id);
        Assert.Equal(["Added later", "Kept"], tracker.Activities.Where(a => !a.IsTracker).Select(a => a.Name).Order());
    }

    [Fact]
    public async Task A_missing_point_changes_nothing()
    {
        Add(Check("Sport"));

        await Assert.ThrowsAsync<FormatException>(() => History.UndoAsync(Guid.NewGuid()));

        Assert.Single(Tracker.Activities);
        Assert.Empty(await Points.ListAsync());
    }

    [Fact]
    public void Settings_lists_the_last_changes_and_undoes_one_in_a_tap()
    {
        var (tracker, points) = HistoryApp();
        var cut = Render<HistoryCard>();
        Assert.NotEmpty(cut.FindAll("[data-testid=history-empty]")); // a new app
        Sync(tracker.SaveActivityAsync(Check("Kept")));

        Time.Advance(TimeSpan.FromMinutes(5));
        Sync(tracker.SaveActivityAsync(Check("Added later")));
        cut.WaitForAssertion(() => Assert.Contains("Added later added", cut.Find("[data-testid=history-change]").TextContent));
        Assert.Contains("09:35", cut.Find("[data-testid=history-change]").TextContent);

        cut.Find("[data-testid=history-undo]").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Kept"], tracker.Activities.Where(a => !a.IsTracker).Select(a => a.Name)));
        Assert.StartsWith("Back to 09:35", Services.GetRequiredService<ToastService>().Current!.Message);
        cut.WaitForAssertion(() => Assert.Contains("Undo", cut.Find("[data-testid=history-change] strong").TextContent));
    }

    [Fact]
    public void Restoring_a_backup_and_resetting_are_changes_that_can_be_undone()
    {
        var (tracker, points) = HistoryApp();
        Sync(tracker.SaveActivityAsync(Check("Mine")));
        var other = new TrackerService(new Core.Persistence.InMemoryTrackerStore(), Time);
        Sync(other.SaveActivityAsync(Check("Imported")));
        var cut = Render<SettingsPage>();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(other.Export(), "backup.json"));
        cut.WaitForAssertion(() => Assert.Equal("Imported", Assert.Single(tracker.Activities).Name));
        var restored = Sync(points.ListAsync())[0];
        Assert.Equal("Backup restored", RestorePoints.Title(restored));
        Assert.Contains("Mine", Sync(points.LoadAsync(restored.Id)));

        Time.Advance(TimeSpan.FromMinutes(1));
        cut.Find("[data-testid=reset-data] button").Click();
        cut.Find("[data-testid=reset-data] button").Click();

        cut.WaitForAssertion(() => Assert.Empty(tracker.Activities));
        Assert.Equal("Data reset", RestorePoints.Title(Sync(points.ListAsync())[0]));
    }
    /// <summary>Storage that refuses new restore point data past a number of points, like a full browser quota.</summary>
    private sealed class FullStorage(int maxDataKeys) : IKeyValueStorage
    {
        private readonly MemoryKeyValueStorage _inner = new();

        public Task<string?> GetAsync(string key) => _inner.GetAsync(key);

        public Task SetAsync(string key, string value)
        {
            if (key.StartsWith(RestorePointStore.DataKeyPrefix)
                && _inner.Keys.Count(k => k.StartsWith(RestorePointStore.DataKeyPrefix)) >= maxDataKeys)
            {
                throw new InvalidOperationException("QuotaExceededError");
            }

            return _inner.SetAsync(key, value);
        }

        public Task RemoveAsync(string key) => _inner.RemoveAsync(key);
    }
}
