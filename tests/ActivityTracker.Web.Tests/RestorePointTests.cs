using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Restore points (#44): daily points before the first change of a day, checkpoints, restore and undo.</summary>
public class RestorePointTests : WebTestBase
{
    private readonly MemoryKeyValueStorage _storage = new();

    public RestorePointTests()
    {
        Services.AddSingleton<IKeyValueStorage>(_storage); // the browser storage needs real JS
    }

    private RestorePointService History => Services.GetRequiredService<RestorePointService>();

    private RestorePointStore Points => Services.GetRequiredService<RestorePointStore>();

    /// <summary>A tracker saving through the history store, like the apps do.</summary>
    private (TrackerService Tracker, RestorePointStore Points) HistoryTracker(IKeyValueStorage storage)
    {
        var points = new RestorePointStore(storage);
        var tracker = new TrackerService(new HistoryTrackerStore(new KeyValueTrackerStore(storage), points, Time), Time);
        Sync(tracker.EnsureLoadedAsync());
        return (tracker, points);
    }

    [Fact]
    public async Task The_first_change_of_a_day_keeps_the_data_as_it_was()
    {
        var (tracker, points) = HistoryTracker(_storage);
        await tracker.SaveActivityAsync(Check("Monday's"));
        Assert.Empty(await points.ListAsync()); // a new app: nothing to go back to

        Time.Advance(TimeSpan.FromDays(1));
        await tracker.SaveActivityAsync(Check("Tuesday's"));
        await tracker.SaveActivityAsync(Check("Tuesday's too"));

        var daily = Assert.Single(await points.ListAsync());
        Assert.Equal(RestorePointKind.Daily, daily.Kind);
        Assert.Equal(Time.GetLocalNow().DateTime, daily.CreatedAt);
        var saved = Core.Persistence.TrackerJson.Deserialize(await points.LoadAsync(daily.Id));
        Assert.Contains(saved.Activities, a => a.Name == "Monday's");
        Assert.DoesNotContain(saved.Activities, a => a.Name.StartsWith("Tuesday"));
        Assert.Equal(saved.Activities.Count, daily.Activities);
    }

    [Fact]
    public async Task A_day_without_changes_makes_no_point()
    {
        var (tracker, points) = HistoryTracker(_storage);
        await tracker.SaveActivityAsync(Check("Sport"));

        Time.Advance(TimeSpan.FromDays(1));
        var (reopened, _) = HistoryTracker(_storage); // the app opened again, nothing changed

        Assert.Empty(await points.ListAsync());
        Assert.Single(reopened.Activities, a => a.Name == "Sport");
    }

    [Fact]
    public async Task History_stays_bounded_and_leaves_no_orphan_data()
    {
        var (tracker, points) = HistoryTracker(_storage);
        for (var day = 0; day < 60; day++)
        {
            Time.Advance(TimeSpan.FromDays(1));
            await tracker.SaveActivityAsync(Check($"Day {day}"));
        }

        var list = await points.ListAsync();
        Assert.InRange(list.Count, RestorePoints.DailyDays, RestorePoints.DailyDays + RestorePoints.WeeklyWeeks + 1);
        var dataKeys = _storage.Keys.Where(k => k.StartsWith(RestorePointStore.DataKeyPrefix)).ToHashSet();
        Assert.Equal(list.Select(p => RestorePointStore.DataKey(p.Id)).ToHashSet(), dataKeys);
    }

    [Fact]
    public async Task A_full_storage_makes_room_with_the_oldest_points()
    {
        var storage = new FullStorage(maxDataKeys: 2);
        var (tracker, points) = HistoryTracker(storage);
        for (var day = 0; day < 4; day++)
        {
            Time.Advance(TimeSpan.FromDays(1));
            await tracker.SaveActivityAsync(Check($"Day {day}"));
        }

        var list = await points.ListAsync();
        Assert.Equal(2, list.Count);
        Assert.Equal(Time.GetLocalNow().DateTime, list[0].CreatedAt);
        Assert.Equal(4, tracker.Activities.Count(a => a.Name.StartsWith("Day"))); // the data itself is always saved
    }

    [Fact]
    public async Task A_restore_can_be_undone()
    {
        Add(Check("Kept"));
        var checkpoint = await History.CreateCheckpointAsync("Before cleanup");
        Add(Check("Added later"));

        var before = await History.RestoreAsync(checkpoint.Id);

        Assert.Equal(["Kept"], Tracker.Activities.Select(a => a.Name));
        Assert.Equal(RestorePointKind.BeforeRestore, before!.Kind);
        await History.RestoreAsync(before.Id);
        Assert.Equal(["Added later", "Kept"], Tracker.Activities.Select(a => a.Name).Order());
    }

    [Fact]
    public async Task A_missing_point_changes_nothing()
    {
        Add(Check("Sport"));

        await Assert.ThrowsAsync<FormatException>(() => History.RestoreAsync(Guid.NewGuid()));

        Assert.Single(Tracker.Activities);
        Assert.Empty(await Points.ListAsync());
    }

    [Fact]
    public void Settings_lists_points_makes_checkpoints_and_restores_with_confirmation()
    {
        Add(Check("Kept"));
        var cut = Render<RestorePointsCard>();
        Assert.NotEmpty(cut.FindAll("[data-testid=restore-empty]"));

        cut.Find("[data-testid=checkpoint-name]").Change("Before cleanup");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Before cleanup", cut.Find("[data-testid=restore-point]").TextContent));
        Assert.Contains("1 activity · 0 entries · 0 tasks", cut.Find("[data-testid=restore-point]").TextContent);
        Assert.True(string.IsNullOrEmpty(cut.Find("[data-testid=checkpoint-name]").GetAttribute("value")));

        Time.Advance(TimeSpan.FromMinutes(5));
        Add(Check("Added later"));
        var restore = cut.Find("[data-testid=restore-point] button");
        restore.Click();
        Assert.Equal(2, Tracker.Activities.Count); // the first tap only asks to confirm
        cut.Find("[data-testid=restore-point] button").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Kept"], Tracker.Activities.Select(a => a.Name)));
        var toasts = Services.GetRequiredService<ToastService>();
        Assert.StartsWith("Restored \"Before cleanup\"", toasts.Current!.Message);
        Assert.Equal("Undo", toasts.Current.ActionLabel);
        cut.WaitForAssertion(() => Assert.Contains("Before restoring", cut.Find("[data-testid=restore-point]").TextContent));
    }

    [Fact]
    public void Importing_and_deleting_everything_keep_the_data_as_it_was()
    {
        Add(Check("Mine"));
        var other = new TrackerService(new Core.Persistence.InMemoryTrackerStore(), Time);
        Sync(other.SaveActivityAsync(Check("Imported")));
        var cut = Render<SettingsPage>();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("{oops", "bad.json"));
        cut.WaitForAssertion(() => Assert.Contains("not a valid", cut.Find("[role=alert]").TextContent));
        Assert.Empty(Sync(Points.ListAsync())); // an invalid file changes nothing

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(other.Export(), "backup.json"));
        cut.WaitForAssertion(() => Assert.Equal("Imported", Assert.Single(Tracker.Activities).Name));
        var import = Assert.Single(Sync(Points.ListAsync()));
        Assert.Equal(RestorePointKind.BeforeImport, import.Kind);
        Assert.Contains("Mine", Sync(Points.LoadAsync(import.Id)));

        Time.Advance(TimeSpan.FromMinutes(1));
        var delete = cut.FindAll("button").First(b => b.TextContent.Contains("Delete all data"));
        delete.Click();
        cut.FindAll("button").First(b => b.TextContent.Contains("Really delete")).Click();

        cut.WaitForAssertion(() => Assert.Empty(Tracker.Activities));
        Assert.Equal(RestorePointKind.BeforeClear, Sync(Points.ListAsync())[0].Kind);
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
