using System.Net.Http;
using System.Net.Sockets;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Tests;

/// <summary>The diagnostic log's text (#88): one line per entry, bounded, and a header without personal data.</summary>
public class DiagnosticLogFormatTests
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 16, 9, 30, 0, TimeSpan.FromHours(1));

    [Fact]
    public void Entry_has_the_utc_time_the_level_the_area_and_the_message()
    {
        var entry = DiagnosticLogFormat.Entry(Monday, DiagnosticLevel.Warning, "update", "api.github.com: no answer");

        Assert.Equal("2026-11-16T08:30:00.000Z WARN  [update] api.github.com: no answer", entry);
    }

    [Fact]
    public void Extra_lines_of_a_message_are_indented_so_they_stay_in_the_entry()
    {
        var entry = DiagnosticLogFormat.Entry(Monday, DiagnosticLevel.Error, "page", "Boom\r\n   at A.B()\n\n  at C.D()");

        Assert.Equal("2026-11-16T08:30:00.000Z ERROR [page] Boom\n    at A.B()\n    at C.D()", entry);
        Assert.Single(DiagnosticLogFormat.Entries(entry));
    }

    [Fact]
    public void A_very_long_message_is_cut()
    {
        var entry = DiagnosticLogFormat.Entry(Monday, DiagnosticLevel.Info, "app", new string('x', 10_000));

        Assert.True(entry.Length < DiagnosticLogFormat.MaxMessageChars + 100);
        Assert.EndsWith("…", entry);
    }

    [Fact]
    public void Area_never_breaks_the_line_format()
    {
        Assert.Contains("[my-area]", DiagnosticLogFormat.Entry(Monday, DiagnosticLevel.Info, "my -area\n", "x"));
        Assert.Contains("[app]", DiagnosticLogFormat.Entry(Monday, DiagnosticLevel.Info, " ", "x"));
    }

    [Fact]
    public void Append_keeps_the_entries_in_order()
    {
        var log = DiagnosticLogFormat.Append(null, "a");
        log = DiagnosticLogFormat.Append(log, "b\n    more");
        log = DiagnosticLogFormat.Append(log, "c");

        Assert.Equal(["a", "b\n    more", "c"], DiagnosticLogFormat.Entries(log));
        Assert.Equal(3, DiagnosticLogFormat.Count(log));
        Assert.Equal(0, DiagnosticLogFormat.Count(null));
        Assert.Equal(0, DiagnosticLogFormat.Count(""));
    }

    [Fact]
    public void Append_drops_the_oldest_entries_beyond_the_count()
    {
        string? log = null;
        for (var i = 0; i < DiagnosticLogFormat.MaxEntries + 20; i++)
        {
            log = DiagnosticLogFormat.Append(log, $"entry {i}");
        }

        var entries = DiagnosticLogFormat.Entries(log);
        Assert.Equal(DiagnosticLogFormat.MaxEntries, entries.Count);
        Assert.Equal("entry 20", entries[0]);
        Assert.Equal($"entry {DiagnosticLogFormat.MaxEntries + 19}", entries[^1]);
    }

    [Fact]
    public void Append_drops_the_oldest_entries_beyond_the_size()
    {
        var big = new string('x', 999);
        string? log = null;
        for (var i = 0; i < 300; i++)
        {
            log = DiagnosticLogFormat.Append(log, $"{i:000}{big}");
        }

        Assert.True(log!.Length <= DiagnosticLogFormat.MaxChars);
        Assert.Equal(DiagnosticLogFormat.MaxChars / 1003, DiagnosticLogFormat.Count(log));
        Assert.StartsWith("299", DiagnosticLogFormat.Entries(log)[^1]);
    }

    [Fact]
    public void Append_always_keeps_the_new_entry()
    {
        var log = DiagnosticLogFormat.Append("old", new string('x', 50), maxEntries: 10, maxChars: 20);

        Assert.Equal([new string('x', 50)], DiagnosticLogFormat.Entries(log));
    }

    [Fact]
    public void Describe_gives_the_type_and_message_of_each_inner_exception()
    {
        var ex = new HttpRequestException("No such host is known. (api.github.com:443)", new SocketException(11001));

        var text = DiagnosticLogFormat.Describe(ex);

        Assert.StartsWith("HttpRequestException: No such host is known. (api.github.com:443) → SocketException: ", text);
    }

    [Fact]
    public void Describe_opens_aggregate_exceptions()
    {
        var ex = new AggregateException(new InvalidOperationException("inner"));

        Assert.EndsWith("→ InvalidOperationException: inner", DiagnosticLogFormat.Describe(ex));
    }

    [Fact]
    public void Describe_with_stack_lists_the_first_frames()
    {
        Exception caught;
        try
        {
            throw new InvalidOperationException("boom");
        }
        catch (InvalidOperationException ex)
        {
            caught = ex;
        }

        var lines = DiagnosticLogFormat.DescribeWithStack(caught).Split('\n');

        Assert.Equal("InvalidOperationException: boom", lines[0]);
        Assert.StartsWith("at ", lines[1]);
        Assert.Contains(nameof(Describe_with_stack_lists_the_first_frames), lines[1]);
    }

    [Fact]
    public void Report_starts_with_the_header_then_the_entries()
    {
        var header = new DiagnosticHeader("1.3.3", "Android 14 (API 34)", "Google Pixel 8", "Europe/Paris (UTC+01:00)", "EveryChange", Monday);
        var log = DiagnosticLogFormat.Append(DiagnosticLogFormat.Append(null, "first"), "second");

        var report = DiagnosticLogFormat.Report(header, log);

        Assert.Equal(
            "Activity Tracker diagnostic log\n" +
            "App version: 1.3.3\n" +
            "Platform: Android 14 (API 34)\n" +
            "Device: Google Pixel 8\n" +
            "Time zone: Europe/Paris (UTC+01:00)\n" +
            "Update channel: EveryChange\n" +
            "Created: 2026-11-16T08:30:00Z\n" +
            "Entries: 2 (oldest first, times in UTC)\n" +
            "----\n" +
            "first\n" +
            "second\n",
            report);
    }

    [Fact]
    public void Report_without_a_device_or_entries()
    {
        var header = new DiagnosticHeader("1.3.3", "Web: Mozilla/5.0", null, "UTC (UTC+00:00)", "none", Monday);

        var report = DiagnosticLogFormat.Report(header, null);

        Assert.DoesNotContain("Device:", report);
        Assert.Contains("Entries: 0", report);
        Assert.EndsWith("----\n", report);
    }

    [Fact]
    public void Time_zone_shows_its_offset_at_that_time()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test/West", TimeSpan.FromHours(-3.5), "West", "West");

        Assert.Equal("Test/West (UTC-03:30)", DiagnosticLogFormat.TimeZone(zone, Monday));
        Assert.Equal("UTC (UTC+00:00)", DiagnosticLogFormat.TimeZone(TimeZoneInfo.Utc, Monday));
    }

    [Fact]
    public void File_name_has_the_day()
    {
        Assert.Equal("activity-tracker-log-2026-11-16.txt", DiagnosticLogFormat.FileName(new DateOnly(2026, 11, 16)));
    }
}
