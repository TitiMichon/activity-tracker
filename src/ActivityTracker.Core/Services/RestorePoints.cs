using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The change history (#128, was restore points #44): the data as it was before each of the last <see cref="HistorySize"/>
/// changes, to undo them. What to keep, how the data is stored (compressed) and how points are described.
/// </summary>
public static class RestorePoints
{
    /// <summary>Changes kept in the history: the newest ones.</summary>
    public const int HistorySize = 3;

    /// <summary>
    /// Characters all the stored data may take. The browser gives an app about 5 million characters of storage in all,
    /// shared with the data itself; compressed points are usually a tenth of the data.
    /// </summary>
    public const int MaxTotalSize = 1_500_000;

    private const string GzipPrefix = "gz:";
    private const string RawPrefix = "raw:";

    /// <summary>
    /// The points to keep, newest first: the last <see cref="HistorySize"/>, of any kind (points made by older versions
    /// go as new changes come). Then, while the stored data is over <paramref name="maxSize"/>, the oldest go; the newest always stays.
    /// </summary>
    public static IReadOnlyList<RestorePoint> Keep(IEnumerable<RestorePoint> points, int maxSize = MaxTotalSize)
    {
        var keep = points.OrderByDescending(p => p.CreatedAt).Take(HistorySize).ToList();
        var total = keep.Sum(p => (long)p.Size);
        while (total > maxSize && keep.Count > 1)
        {
            total -= keep[^1].Size;
            keep.RemoveAt(keep.Count - 1);
        }

        return keep;
    }

    /// <summary>
    /// Describes the data of a new point (counts, hash); <paramref name="data"/> is <paramref name="json"/> already read,
    /// when the caller has it. Unreadable data still gets a point, with no counts.
    /// </summary>
    public static RestorePoint Describe(string json, RestorePointKind kind, DateTime now, string? label = null, TrackerData? data = null)
    {
        var point = new RestorePoint { CreatedAt = now, Kind = kind, Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim(), Hash = Hash(json) };
        try
        {
            data ??= TrackerJson.Deserialize(json);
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

    /// <summary>The change ("Mood logged"), or for a point of an older version "Start of the day", "Before restoring"...</summary>
    public static string Title(RestorePoint point) => point.Kind switch
    {
        RestorePointKind.Change => point.Label ?? "Change",
        RestorePointKind.Daily => "Start of the day",
        RestorePointKind.Manual => point.Label ?? "Checkpoint",
        RestorePointKind.BeforeRestore => "Before restoring",
        RestorePointKind.BeforeImport => "Before importing a backup",
        RestorePointKind.BeforeClear => "Before deleting all data",
        _ => point.Kind.ToString(),
    };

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
}
