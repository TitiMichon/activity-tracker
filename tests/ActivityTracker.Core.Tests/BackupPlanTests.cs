using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Tests;

/// <summary>Automatic backups (#45): schedule, reminder when old, file names and clean-up.</summary>
public class BackupPlanTests
{
    private static readonly DateTime Now = TestData.Monday.ToDateTime(new TimeOnly(9, 30));

    private static BackupSettings WithFolder(BackupFrequency frequency = BackupFrequency.Weekly, DateTime? last = null) => new()
    {
        Frequency = frequency,
        Folder = "content://tree/backups",
        FolderName = "Backups",
        LastBackup = last,
    };

    [Fact]
    public void Nothing_is_due_without_a_folder_or_when_off()
    {
        Assert.Null(BackupPlan.DueDate(new BackupSettings { Frequency = BackupFrequency.Weekly }, TestData.Monday));
        Assert.Null(BackupPlan.DueDate(WithFolder(BackupFrequency.Off), TestData.Monday));
        Assert.False(BackupPlan.IsDue(new BackupSettings(), Now));
        Assert.Null(BackupPlan.NextRun(WithFolder(BackupFrequency.Off), Now));
    }

    [Fact]
    public void A_folder_never_backed_up_to_is_due_now()
    {
        var settings = WithFolder();

        Assert.True(BackupPlan.IsDue(settings, Now));
        Assert.Equal(Now, BackupPlan.NextRun(settings, Now));
    }

    [Theory]
    [InlineData(BackupFrequency.Weekly, -7, true)]
    [InlineData(BackupFrequency.Weekly, -6, false)]
    [InlineData(BackupFrequency.Daily, -1, true)]
    [InlineData(BackupFrequency.Daily, 0, false)]
    public void A_backup_is_due_once_its_interval_has_passed_in_days(BackupFrequency frequency, int lastDaysAgo, bool due)
    {
        // Written late in the evening: the next one is due on the day, whatever the time.
        var settings = WithFolder(frequency, Now.Date.AddDays(lastDaysAgo).AddHours(23));

        Assert.Equal(due, BackupPlan.IsDue(settings, Now));
    }

    [Fact]
    public void The_next_background_backup_runs_at_night_on_the_due_day()
    {
        var settings = WithFolder(BackupFrequency.Weekly, new DateTime(2026, 11, 12, 20, 0, 0));

        Assert.Equal(new DateOnly(2026, 11, 19), BackupPlan.DueDate(settings, TestData.Monday));
        Assert.Equal(new DateTime(2026, 11, 19, 3, 0, 0), BackupPlan.NextRun(settings, Now));
    }

    [Fact]
    public void A_failed_backup_waits_before_trying_again()
    {
        var settings = WithFolder(BackupFrequency.Daily, Now.AddDays(-3));
        settings.LastError = "Folder gone";
        settings.LastAttempt = Now.AddHours(-1);

        Assert.False(BackupPlan.IsDue(settings, Now));
        Assert.Equal(Now.AddHours(5), BackupPlan.NextRun(settings, Now));
        Assert.True(BackupPlan.IsDue(settings, Now.AddHours(5)));
    }

    [Fact]
    public void Never_backed_up_is_old()
    {
        Assert.True(BackupPlan.IsOld(new BackupSettings(), TestData.Monday));
        Assert.Null(BackupPlan.DaysSince(new BackupSettings(), TestData.Monday));
    }

    [Theory]
    // Without a folder (web app) the reminder is the schedule: it shows as soon as a backup is due.
    [InlineData(false, BackupFrequency.Weekly, 6, false)]
    [InlineData(false, BackupFrequency.Weekly, 7, true)]
    [InlineData(false, BackupFrequency.Daily, 1, true)]
    // Automatic backups: only when they have not worked for a while.
    [InlineData(true, BackupFrequency.Weekly, 9, false)]
    [InlineData(true, BackupFrequency.Weekly, 10, true)]
    [InlineData(true, BackupFrequency.Daily, 2, false)]
    [InlineData(true, BackupFrequency.Daily, 3, true)]
    // Off: still a reminder after two weeks.
    [InlineData(false, BackupFrequency.Off, 13, false)]
    [InlineData(true, BackupFrequency.Off, 14, true)]
    public void The_reminder_shows_when_the_last_backup_is_old(bool folder, BackupFrequency frequency, int daysAgo, bool old)
    {
        var settings = folder ? WithFolder(frequency) : new BackupSettings { Frequency = frequency };
        settings.LastBackup = Now.AddDays(-daysAgo);

        Assert.Equal(daysAgo, BackupPlan.DaysSince(settings, TestData.Monday));
        Assert.Equal(old, BackupPlan.IsOld(settings, TestData.Monday));
    }

    [Theory]
    [InlineData(0, "today")]
    [InlineData(1, "yesterday")]
    [InlineData(12, "12 days ago")]
    public void Ages_read_naturally(int days, string text) => Assert.Equal(text, BackupPlan.Age(days));

    [Fact]
    public void One_file_per_day_and_only_the_most_recent_are_kept()
    {
        Assert.Equal("activity-tracker-backup-2026-11-16.json", BackupPlan.FileName(TestData.Monday));

        var files = Enumerable.Range(0, 10).Select(i => BackupPlan.FileName(TestData.Monday.AddDays(-7 * i)))
            .Concat(["notes.txt", "activity-tracker-backup-2020-01-01 (1).json", "activity-tracker-2020-01-01.json"])
            .Reverse()
            .ToList();

        var deleted = BackupPlan.FilesToDelete(files);

        // The two oldest backups go; the user's own files and exports are never touched.
        Assert.Equal(["activity-tracker-backup-2026-09-21.json", "activity-tracker-backup-2026-09-14.json"], deleted);
    }

    [Fact]
    public void Settings_round_trip_and_unreadable_ones_give_the_defaults()
    {
        var settings = WithFolder(BackupFrequency.Daily, Now);
        settings.LastFile = BackupPlan.FileName(TestData.Monday);

        var read = BackupPlan.ParseSettings(BackupPlan.FormatSettings(settings));

        Assert.Equal(BackupFrequency.Daily, read.Frequency);
        Assert.Equal(settings.Folder, read.Folder);
        Assert.Equal(Now, read.LastBackup);
        Assert.Equal(settings.LastFile, read.LastFile);
        Assert.Equal(BackupFrequency.Weekly, BackupPlan.ParseSettings("{oops").Frequency);
        Assert.Null(BackupPlan.ParseSettings(null).LastBackup);
    }
}
