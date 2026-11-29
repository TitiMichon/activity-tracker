using System.Globalization;
using System.Text;

namespace ActivityTracker.Core.Services;

public enum DiagnosticLevel
{
    Info,
    Warning,
    Error,
}

/// <summary>What the top of a sent log says about the app and the device. Never anything the user entered.</summary>
/// <param name="Platform">E.g. "Android 14 (API 34)" or "Web: Mozilla/5.0 …".</param>
/// <param name="Device">Maker and model on Android; null in the browser.</param>
/// <param name="TimeZone">E.g. "Europe/Paris (UTC+01:00)".</param>
public sealed record DiagnosticHeader(
    string AppVersion,
    string Platform,
    string? Device,
    string TimeZone,
    string UpdateChannel,
    DateTimeOffset CreatedAt);

/// <summary>
/// The diagnostic log (#88) as text: one entry per line ("2026-11-16T09:30:00.000Z WARN  [update] …"), extra lines of
/// an entry (a stack trace) indented. The log keeps the newest entries within <see cref="MaxEntries"/> and
/// <see cref="MaxChars"/>, so it never grows without bound.
/// </summary>
public static class DiagnosticLogFormat
{
    public const int MaxEntries = 500;

    /// <summary>About 200 KB.</summary>
    public const int MaxChars = 200_000;

    public const int MaxMessageChars = 4_000;

    /// <summary>Stack frames kept for an unhandled exception.</summary>
    public const int MaxStackFrames = 12;

    private const string Continuation = "    ";

    /// <summary>One entry: UTC time, level, area and the message (its extra lines indented).</summary>
    public static string Entry(DateTimeOffset at, DiagnosticLevel level, string area, string message)
    {
        if (message.Length > MaxMessageChars)
        {
            message = message[..MaxMessageChars] + "…";
        }

        var lines = message.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToList();
        var text = new StringBuilder()
            .Append(at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture))
            .Append(' ')
            .Append(Level(level).PadRight(5))
            .Append(" [").Append(Area(area)).Append(']');
        if (lines.Count > 0)
        {
            text.Append(' ').Append(lines[0]);
        }

        foreach (var line in lines.Skip(1))
        {
            text.Append('\n').Append(Continuation).Append(line);
        }

        return text.ToString();
    }

    /// <summary>The entries of a log, oldest first (each one with its extra lines).</summary>
    public static IReadOnlyList<string> Entries(string? log)
    {
        var entries = new List<string>();
        if (string.IsNullOrEmpty(log))
        {
            return entries;
        }

        StringBuilder? current = null;
        foreach (var line in log.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (char.IsWhiteSpace(line[0]) && current is not null)
            {
                current.Append('\n').Append(line);
                continue;
            }

            if (current is not null)
            {
                entries.Add(current.ToString());
            }

            current = new StringBuilder(line);
        }

        if (current is not null)
        {
            entries.Add(current.ToString());
        }

        return entries;
    }

    public static int Count(string? log) => Entries(log).Count;

    /// <summary>Adds an entry at the end, then drops the oldest ones beyond the limits.</summary>
    public static string Append(string? log, string entry, int maxEntries = MaxEntries, int maxChars = MaxChars)
    {
        var entries = new List<string>(Entries(log)) { entry };
        var length = entries.Sum(e => e.Length + 1);
        var skip = 0;
        while (entries.Count - skip > 1 && (entries.Count - skip > maxEntries || length > maxChars))
        {
            length -= entries[skip].Length + 1;
            skip++;
        }

        return string.Join('\n', entries.Skip(skip));
    }

    /// <summary>
    /// The exception's type and message, then those of each inner exception, e.g.
    /// "HttpRequestException: No such host is known. → SocketException: No such host is known."
    /// </summary>
    public static string Describe(Exception exception)
    {
        var parts = new List<string>();
        for (Exception? ex = exception; ex is not null && parts.Count < 8; ex = Inner(ex))
        {
            var message = ex.Message.Replace("\r", " ").Replace("\n", " ").Trim();
            parts.Add(message.Length > 0 ? $"{ex.GetType().Name}: {message}" : ex.GetType().Name);
        }

        return string.Join(" → ", parts);
    }

    /// <summary><see cref="Describe"/> followed by the first stack frames of the exception, one per line.</summary>
    public static string DescribeWithStack(Exception exception, int maxFrames = MaxStackFrames)
    {
        var frames = (exception.StackTrace ?? "")
            .Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.StartsWith("at ", StringComparison.Ordinal))
            .Take(maxFrames);
        return string.Join('\n', new[] { Describe(exception) }.Concat(frames));
    }

    /// <summary>The file sent by "Send log": the header, then the entries (oldest first).</summary>
    public static string Report(DiagnosticHeader header, string? log)
    {
        var entries = Entries(log);
        var text = new StringBuilder()
            .Append("Activity Tracker diagnostic log\n")
            .Append("App version: ").Append(header.AppVersion).Append('\n')
            .Append("Platform: ").Append(header.Platform).Append('\n');
        if (!string.IsNullOrWhiteSpace(header.Device))
        {
            text.Append("Device: ").Append(header.Device).Append('\n');
        }

        text.Append("Time zone: ").Append(header.TimeZone).Append('\n')
            .Append("Update channel: ").Append(header.UpdateChannel).Append('\n')
            .Append("Created: ").Append(header.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)).Append('\n')
            .Append("Entries: ").Append(entries.Count.ToString(CultureInfo.InvariantCulture)).Append(" (oldest first, times in UTC)\n")
            .Append("----\n");
        foreach (var entry in entries)
        {
            text.Append(entry).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>E.g. "Europe/Paris (UTC+01:00)" at the given time.</summary>
    public static string TimeZone(TimeZoneInfo zone, DateTimeOffset at)
    {
        var offset = zone.GetUtcOffset(at);
        var sign = offset < TimeSpan.Zero ? "-" : "+";
        return $"{zone.Id} (UTC{sign}{offset.Duration():hh\\:mm})";
    }

    /// <summary>The file name of a sent log, e.g. "activity-tracker-log-2026-11-16.txt".</summary>
    public static string FileName(DateOnly day) => $"activity-tracker-log-{day:yyyy-MM-dd}.txt";

    private static string Level(DiagnosticLevel level) => level switch
    {
        DiagnosticLevel.Warning => "WARN",
        DiagnosticLevel.Error => "ERROR",
        _ => "INFO",
    };

    private static string Area(string area)
    {
        var clean = new string(area.Where(c => !char.IsWhiteSpace(c) && c is not '[' and not ']').ToArray());
        return clean.Length > 0 ? clean : "app";
    }

    private static Exception? Inner(Exception ex) =>
        ex is AggregateException { InnerExceptions.Count: > 0 } aggregate ? aggregate.InnerExceptions[0] : ex.InnerException;
}
