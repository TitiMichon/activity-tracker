using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Restore points (#44): what to keep (bounded history), how the data is stored (compressed) and how points are described.
/// </summary>
public static class RestorePoints
{
    /// <summary>Daily points kept one per day for this many days...</summary>
    public const int DailyDays = 7;

    /// <summary>...then one per week for this many weeks more; older ones are removed.</summary>
    public const int WeeklyWeeks = 4;

    public const int MaxManual = 10;

    /// <summary>"Before restore / import / delete" points kept, at most this many days.</summary>
    public const int MaxSafety = 5;

    public const int SafetyDays = 30;

    /// <summary>
    /// Characters all the stored data may take. The browser gives an app about 5 million characters of storage in all,
    /// shared with the data itself; compressed points are usually a tenth of the data.
    /// </summary>
    public const int MaxTotalSize = 1_500_000;

    private const string GzipPrefix = "gz:";
    private const string RawPrefix = "raw:";

    public static bool IsSafety(RestorePointKind kind) =>
        kind is RestorePointKind.BeforeRestore or RestorePointKind.BeforeImport or RestorePointKind.BeforeClear;

    /// <summary>True when today has no daily point yet: the next change saves the data as it was before it.</summary>
    public static bool NeedsDaily(IEnumerable<RestorePoint> points, DateOnly today) =>
        !points.Any(p => p.Kind == RestorePointKind.Daily && DateOnly.FromDateTime(p.CreatedAt) == today);

    /// <summary>
    /// The points to keep, newest first: daily ones for the last <see cref="DailyDays"/> days, then the first of each
    /// week for <see cref="WeeklyWeeks"/> weeks; the last <see cref="MaxManual"/> checkpoints; the last
    /// <see cref="MaxSafety"/> safety points of the last <see cref="SafetyDays"/> days. Then, while the stored data is
    /// over <paramref name="maxSize"/>, the oldest automatic points go first, checkpoints last; the newest point always stays.
    /// </summary>
    public static IReadOnlyList<RestorePoint> Keep(IEnumerable<RestorePoint> points, DateTime now, int maxSize = MaxTotalSize)
    {
        var all = points.ToList();
        var today = DateOnly.FromDateTime(now);
        var keep = new List<RestorePoint>();

        var daily = all.Where(p => p.Kind == RestorePointKind.Daily)
            .GroupBy(p => DateOnly.FromDateTime(p.CreatedAt))
            .Select(g => g.MinBy(p => p.CreatedAt)!)
            .ToList();
        var recentFrom = today.AddDays(-(DailyDays - 1));
        var weeklyFrom = recentFrom.AddDays(-7 * WeeklyWeeks);
        keep.AddRange(daily.Where(p => DateOnly.FromDateTime(p.CreatedAt) >= recentFrom));
        keep.AddRange(daily
            .Where(p => DateOnly.FromDateTime(p.CreatedAt) is var d && d < recentFrom && d >= weeklyFrom)
            .GroupBy(p => DateOnly.FromDateTime(p.CreatedAt).DayNumber / 7) // day 0 is a Monday: Monday-to-Sunday weeks
            .Select(g => g.MinBy(p => p.CreatedAt)!));

        keep.AddRange(all.Where(p => p.Kind == RestorePointKind.Manual).OrderByDescending(p => p.CreatedAt).Take(MaxManual));
        keep.AddRange(all.Where(p => IsSafety(p.Kind) && p.CreatedAt >= now.AddDays(-SafetyDays))
            .OrderByDescending(p => p.CreatedAt).Take(MaxSafety));

        var newest = all.MaxBy(p => p.CreatedAt);
        if (newest is not null && !keep.Contains(newest))
        {
            keep.Add(newest);
        }

        var total = keep.Sum(p => (long)p.Size);
        foreach (var candidate in keep.Where(p => p != newest)
                     .OrderBy(p => p.Kind == RestorePointKind.Manual)
                     .ThenBy(p => p.CreatedAt)
                     .ToList())
        {
            if (total <= maxSize)
            {
                break;
            }

            keep.Remove(candidate);
            total -= candidate.Size;
        }

        return keep.OrderByDescending(p => p.CreatedAt).ToList();
    }

    /// <summary>Describes the data of a new point (counts, hash). Unreadable data still gets a point, with no counts.</summary>
    public static RestorePoint Describe(string json, RestorePointKind kind, DateTime now, string? label = null)
    {
        var point = new RestorePoint { CreatedAt = now, Kind = kind, Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim(), Hash = Hash(json) };
        try
        {
            var data = TrackerJson.Deserialize(json);
            point.Activities = data.Activities.Count;
            point.Entries = data.Entries.Count;
            point.Tasks = data.Tasks.Count;
        }
        catch (FormatException)
        {
            // Kept anyway: restoring it shows the same error as importing it would.
        }

        return point;
    }

    /// <summary>"Start of the day", "Before restoring"... or the checkpoint's name.</summary>
    public static string Title(RestorePoint point) => point.Kind switch
    {
        RestorePointKind.Daily => "Start of the day",
        RestorePointKind.Manual => point.Label ?? "Checkpoint",
        RestorePointKind.BeforeRestore => "Before restoring",
        RestorePointKind.BeforeImport => "Before importing a backup",
        RestorePointKind.BeforeClear => "Before deleting all data",
        _ => point.Kind.ToString(),
    };

    /// <summary>"3 activities · 120 entries · 4 tasks".</summary>
    public static string Summary(RestorePoint point) =>
        $"{Count(point.Activities, "activity", "activities")} · {Count(point.Entries, "entry", "entries")} · {Count(point.Tasks, "task", "tasks")}";

    /// <summary>Stable 64-bit FNV-1a hash of the data (string.GetHashCode changes with every run).</summary>
    public static string Hash(string json)
    {
        var hash = 14695981039346656037UL;
        foreach (var c in json)
        {
            hash = (hash ^ c) * 1099511628211UL;
        }

        return hash.ToString("x16");
    }

    /// <summary>The data compressed for storage (gzip, base64), or as it is where compression is not available.</summary>
    public static string Compress(string json)
    {
        try
        {
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize))
            {
                gzip.Write(Encoding.UTF8.GetBytes(json));
            }

            return GzipPrefix + Convert.ToBase64String(output.ToArray());
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        {
            return RawPrefix + json;
        }
    }

    /// <exception cref="FormatException">The stored data is damaged.</exception>
    public static string Decompress(string stored)
    {
        if (stored.StartsWith(RawPrefix, StringComparison.Ordinal))
        {
            return stored[RawPrefix.Length..];
        }

        if (!stored.StartsWith(GzipPrefix, StringComparison.Ordinal))
        {
            throw new FormatException("This restore point is damaged.");
        }

        try
        {
            using var input = new MemoryStream(Convert.FromBase64String(stored[GzipPrefix.Length..]));
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            throw new FormatException("This restore point is damaged.", ex);
        }
    }

    public static IReadOnlyList<RestorePoint> ParseIndex(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<RestorePoint>>(json, TrackerJson.Options) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string FormatIndex(IEnumerable<RestorePoint> points) => JsonSerializer.Serialize(points, TrackerJson.Options);

    private static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";
}
