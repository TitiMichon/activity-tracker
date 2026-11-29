using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Tests;

/// <summary>Restore points (#44): bounded history, compressed storage, descriptions.</summary>
public class RestorePointsTests
{
    private static readonly DateTime Now = TestData.Monday.ToDateTime(new TimeOnly(9, 30));

    private static RestorePoint Point(RestorePointKind kind, DateTime at, int size = 1000) => new() { Kind = kind, CreatedAt = at, Size = size };

    [Fact]
    public void A_day_needs_its_daily_point_until_one_is_made()
    {
        var yesterday = Point(RestorePointKind.Daily, Now.AddDays(-1));
        var manualToday = Point(RestorePointKind.Manual, Now);

        Assert.True(RestorePoints.NeedsDaily([yesterday, manualToday], TestData.Monday));
        Assert.False(RestorePoints.NeedsDaily([yesterday, Point(RestorePointKind.Daily, Now.AddHours(-1))], TestData.Monday));
    }

    [Fact]
    public void Daily_points_are_kept_every_day_for_a_week_then_weekly_for_a_month()
    {
        var points = Enumerable.Range(0, 60).Select(d => Point(RestorePointKind.Daily, Now.AddDays(-d))).ToList();

        var kept = RestorePoints.Keep(points, Now).Select(p => DateOnly.FromDateTime(p.CreatedAt)).ToList();

        // Every day from Tue 10 Nov, then the first day of each Monday-to-Sunday week back to Tue 13 Oct.
        var expected = Enumerable.Range(0, 7).Select(d => TestData.Monday.AddDays(-d))
            .Concat(new[] { "2026-11-09", "2026-11-02", "2026-10-26", "2026-10-19", "2026-10-13" }.Select(DateOnly.Parse))
            .ToList();
        Assert.Equal(expected, kept);
    }

    [Fact]
    public void Checkpoints_and_safety_points_are_bounded()
    {
        var manual = Enumerable.Range(1, 12).Select(d => Point(RestorePointKind.Manual, Now.AddDays(-d)));
        var safety = Enumerable.Range(1, 7).Select(d => Point(RestorePointKind.BeforeImport, Now.AddHours(-d)))
            .Append(Point(RestorePointKind.BeforeClear, Now.AddDays(-31)));

        var kept = RestorePoints.Keep(manual.Concat(safety), Now);

        Assert.Equal(RestorePoints.MaxManual, kept.Count(p => p.Kind == RestorePointKind.Manual));
        Assert.DoesNotContain(kept, p => p.Kind == RestorePointKind.Manual && p.CreatedAt < Now.AddDays(-RestorePoints.MaxManual));
        Assert.Equal(RestorePoints.MaxSafety, kept.Count(p => p.Kind == RestorePointKind.BeforeImport));
        Assert.DoesNotContain(kept, p => p.Kind == RestorePointKind.BeforeClear);
    }

    [Fact]
    public void Over_budget_the_oldest_automatic_points_go_first()
    {
        var oldDaily = Point(RestorePointKind.Daily, Now.AddDays(-3), 600_000);
        var checkpoint = Point(RestorePointKind.Manual, Now.AddDays(-5), 600_000);
        var newest = Point(RestorePointKind.Daily, Now, 600_000);

        Assert.Equal([newest, checkpoint], RestorePoints.Keep([oldDaily, checkpoint, newest], Now));

        // The newest point stays, even alone over the budget.
        Assert.Equal([newest], RestorePoints.Keep([checkpoint, newest], Now, maxSize: 100));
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

        var point = RestorePoints.Describe(json, RestorePointKind.Manual, Now, "  Before cleanup ");

        Assert.Equal("Before cleanup", RestorePoints.Title(point));
        Assert.Equal("1 activity · 2 entries · 0 tasks", RestorePoints.Summary(point));
        Assert.Equal(Now, point.CreatedAt);
        Assert.Equal(RestorePoints.Hash(json), point.Hash);
        Assert.NotEqual(RestorePoints.Hash(json), RestorePoints.Hash(json + " "));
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
