using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Tests;

/// <summary>The change history (#128, restore points #44): bounded, compressed storage, descriptions.</summary>
public class RestorePointsTests
{
    private static readonly DateTime Now = TestData.Monday.ToDateTime(new TimeOnly(9, 30));

    private static RestorePoint Point(RestorePointKind kind, DateTime at, int size = 1000) => new() { Kind = kind, CreatedAt = at, Size = size };

[Fact]
    public void The_history_keeps_the_last_changes_whatever_their_kind()
    {
        var points = Enumerable.Range(0, 10).Select(i => Point(RestorePointKind.Change, Now.AddMinutes(-i)))
            .Append(Point(RestorePointKind.Daily, Now.AddDays(-1))) // made by an older version
            .ToList();

        var kept = RestorePoints.Keep(points);

        Assert.Equal(RestorePoints.HistorySize, kept.Count);
        Assert.Equal(points.Take(RestorePoints.HistorySize), kept);

        // Older points stay while there are fewer changes than the history keeps.
        var old = Point(RestorePointKind.Manual, Now.AddDays(-5));
        Assert.Equal([points[0], old], RestorePoints.Keep([old, points[0]]));
    }

    [Fact]
    public void Over_budget_the_oldest_go_first()
    {
        var older = Point(RestorePointKind.Change, Now.AddMinutes(-2), 600_000);
        var middle = Point(RestorePointKind.Change, Now.AddMinutes(-1), 600_000);
        var newest = Point(RestorePointKind.Change, Now, 600_000);

        Assert.Equal([newest, middle], RestorePoints.Keep([older, middle, newest], maxSize: 1_500_000));

        // The newest point stays, even alone over the budget.
        Assert.Equal([newest], RestorePoints.Keep([middle, newest], maxSize: 100));
    }
    [Fact]
    public async Task Data_is_compressed_and_comes_back_unchanged()
    {
        var store = TestData.EmptyStore();
        var tracker = new TrackerService(store, TimeProvider.System);
        await tracker.EnsureLoadedAsync();
        var sport = TestData.Check();
        await tracker.SaveActivityAsync(sport);
        for (var i = 0; i < 200; i++)
        {
            await tracker.LogAsync(sport.Id, at: Now.AddDays(-i));
        }

        var json = tracker.Export();
        var stored = RestorePoints.Compress(json);

        Assert.StartsWith("gz:", stored);
        Assert.True(stored.Length < json.Length / 3, $"{stored.Length} vs {json.Length}");
        Assert.Equal(json, RestorePoints.Decompress(stored));
        Assert.Equal("{}", RestorePoints.Decompress("raw:{}"));
        Assert.Throws<FormatException>(() => RestorePoints.Decompress("gz:bm90IGd6aXA="));
        Assert.Throws<FormatException>(() => RestorePoints.Decompress("something else"));
    }

    [Fact]
    public void A_point_describes_its_data()
    {
        var data = new TrackerData();
        var sport = TestData.Check();
        data.Activities.Add(sport);
        data.Entries.Add(TestData.On(sport, TestData.Monday));
        data.Entries.Add(TestData.On(sport, TestData.Monday.AddDays(-1)));
        var json = TrackerJson.Serialize(data);

        var point = RestorePoints.Describe(json, RestorePointKind.Change, Now, "  Sport logged ");

        Assert.Equal("Sport logged", RestorePoints.Title(point));
        Assert.Equal((1, 2, 0), (point.Activities, point.Entries, point.Tasks));
        Assert.Equal(Now, point.CreatedAt);
        Assert.Equal(RestorePoints.Hash(json), point.Hash);
        Assert.NotEqual(RestorePoints.Hash(json), RestorePoints.Hash(json + " "));
        Assert.Equal("Change", RestorePoints.Title(RestorePoints.Describe(json, RestorePointKind.Change, Now, " ")));
        Assert.Equal("Checkpoint", RestorePoints.Title(RestorePoints.Describe(json, RestorePointKind.Manual, Now, " ")));
        Assert.Equal("Start of the day", RestorePoints.Title(RestorePoints.Describe("{oops", RestorePointKind.Daily, Now)));
    }

    [Fact]
    public void The_index_round_trips_and_a_damaged_one_is_empty()
    {
        var point = Point(RestorePointKind.BeforeRestore, Now);
        point.Hash = "abc";

        var read = Assert.Single(RestorePoints.ParseIndex(RestorePoints.FormatIndex([point])));

        Assert.Equal(point.Id, read.Id);
        Assert.Equal(RestorePointKind.BeforeRestore, read.Kind);
        Assert.Empty(RestorePoints.ParseIndex("[oops"));
        Assert.Empty(RestorePoints.ParseIndex(null));
    }
}
