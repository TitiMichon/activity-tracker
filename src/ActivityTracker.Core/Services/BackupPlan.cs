using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Services;

/// <summary>
/// When automatic backups run, when the last one is too old (reminder in Settings), how the files are named
/// and which old ones are removed from the backup folder (#45).
/// </summary>
public static partial class BackupPlan
{
    /// <summary>Automatic backup files kept in the folder; older ones are deleted.</summary>
    public const int KeepFiles = 8;

    /// <summary>Background backups run at night, when the phone is usually charging on Wi-Fi.</summary>
    public static readonly TimeOnly BackgroundTime = new(3, 0);

    /// <summary>After a failure, the next automatic attempt waits this long.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromHours(6);

    private const string FilePrefix = "activity-tracker-backup-";

    public static int? IntervalDays(BackupFrequency frequency) => frequency switch
    {
        BackupFrequency.Daily => 1,
        BackupFrequency.Weekly => 7,
        _ => null,
    };

    /// <summary>Without automatic backups, Settings reminds to back up after this many days.</summary>
    public const int RemindWhenOffDays = 14;

    /// <summary>
    /// The backup is "old" past this many days: Settings reminds to back up. Without a folder (web app, or no folder
    /// chosen yet) the reminder is the backup schedule itself, so it shows as soon as a backup is due. With automatic
    /// backups it only shows when they have stopped working for a while.
    /// </summary>
    public static int RemindAfterDays(BackupSettings settings) => (settings.Folder is null, settings.Frequency) switch
    {
        (_, BackupFrequency.Off) => RemindWhenOffDays,
        (true, var frequency) => IntervalDays(frequency)!.Value,
        (false, BackupFrequency.Daily) => 3,
        _ => 10,
    };

    /// <summary>Day from which the next automatic backup is due; null when they are off or no folder is chosen.</summary>
    public static DateOnly? DueDate(BackupSettings settings, DateOnly today)
    {
        if (settings.Folder is null || IntervalDays(settings.Frequency) is not { } days)
        {
            return null;
        }

        return settings.LastBackup is { } last ? DateOnly.FromDateTime(last).AddDays(days) : today;
    }

    /// <summary>True when an automatic backup should be written now.</summary>
    public static bool IsDue(BackupSettings settings, DateTime now) =>
        DueDate(settings, DateOnly.FromDateTime(now)) is { } due
        && DateOnly.FromDateTime(now) >= due
        && !IsWaitingAfterError(settings, now);

    /// <summary>When the OS should wake the app for the next automatic backup; null: nothing to plan.</summary>
    public static DateTime? NextRun(BackupSettings settings, DateTime now)
    {
        if (DueDate(settings, DateOnly.FromDateTime(now)) is not { } due)
        {
            return null;
        }

        var at = due.ToDateTime(BackgroundTime);
        if (settings.LastError is not null && settings.LastAttempt is { } attempt && attempt + RetryDelay > at)
        {
            at = attempt + RetryDelay;
        }

        return at < now ? now : at;
    }

    /// <summary>Days since the last backup; null when there was none.</summary>
    public static int? DaysSince(BackupSettings settings, DateOnly today) =>
        settings.LastBackup is { } last ? today.DayNumber - DateOnly.FromDateTime(last).DayNumber : null;

    /// <summary>True when Settings should remind to back up: never done, or at least <see cref="RemindAfterDays"/> old.</summary>
    public static bool IsOld(BackupSettings settings, DateOnly today) =>
        DaysSince(settings, today) is not { } days || days >= RemindAfterDays(settings);

    /// <summary>"today", "yesterday", "5 days ago".</summary>
    public static string Age(int days) => days switch
    {
        <= 0 => "today",
        1 => "yesterday",
        _ => $"{days} days ago",
    };

    /// <summary>Name of the backup file written on a day: one per day, the same day overwrites it.</summary>
    public static string FileName(DateOnly date) => $"{FilePrefix}{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.json";

    /// <summary>
    /// Backup files to delete so only the <paramref name="keep"/> most recent remain. Only files named by
    /// <see cref="FileName"/> are considered: anything else in the folder is never touched.
    /// </summary>
    public static IReadOnlyList<string> FilesToDelete(IEnumerable<string> names, int keep = KeepFiles) =>
        names
            .Select(n => (Name: n, Match: BackupFileName().Match(n)))
            .Where(x => x.Match.Success)
            .Select(x => (x.Name, Date: DateOnly.TryParseExact(x.Match.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateOnly?)null))
            .Where(x => x.Date is not null)
            .OrderByDescending(x => x.Date)
            .Skip(keep)
            .Select(x => x.Name)
            .ToList();

    /// <summary>Reads the saved settings; missing or unreadable ones give the defaults.</summary>
    public static BackupSettings ParseSettings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new BackupSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<BackupSettings>(json, TrackerJson.Options) ?? new BackupSettings();
        }
        catch (JsonException)
        {
            return new BackupSettings();
        }
    }

    public static string FormatSettings(BackupSettings settings) => JsonSerializer.Serialize(settings, TrackerJson.Options);

    private static bool IsWaitingAfterError(BackupSettings settings, DateTime now) =>
        settings.LastError is not null && settings.LastAttempt is { } attempt && now < attempt + RetryDelay;

    [GeneratedRegex(@"^activity-tracker-backup-(\d{4}-\d{2}-\d{2})\.json$")]
    private static partial Regex BackupFileName();
}
