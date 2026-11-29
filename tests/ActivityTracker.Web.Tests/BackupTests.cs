using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Automatic backups (#45): reminder and download on the web, folder and schedule on Android.</summary>
public class BackupTests : WebTestBase
{
    private static readonly DateTime NextWeek = new(2026, 11, 23, 3, 0, 0);

    private readonly MemoryKeyValueStorage _storage = new();

    public BackupTests()
    {
        Services.AddSingleton<IKeyValueStorage>(_storage); // the browser storage needs real JS
    }

    private BackupService Backups => Services.GetRequiredService<BackupService>();

    private BackupSettings Saved => BackupPlan.ParseSettings(Sync(_storage.GetAsync(BackupRunner.SettingsKey)));

    private void WithEntry()
    {
        var sport = Add(Check("Sport"));
        Sync(Tracker.LogAsync(sport.Id));
    }

    private void SaveSettings(BackupSettings settings) => Sync(_storage.SetAsync(BackupRunner.SettingsKey, BackupPlan.FormatSettings(settings)));

    [Fact]
    public void Web_reminds_to_back_up_and_one_tap_downloads_the_backup()
    {
        WithEntry();
        var cut = Render<SettingsPage>();

        Assert.Contains("never backed up", cut.Find("[data-testid=backup-reminder]").TextContent);
        Assert.Contains("cannot save files on its own", cut.Find("[data-testid=backup-web-hint]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=backup-choose-folder]"));

        cut.Find("[data-testid=backup-now-reminder]").Click();

        var call = JSInterop.VerifyInvoke("tracker.download");
        Assert.Equal("activity-tracker-backup-2026-11-16.json", call.Arguments[0]);
        Assert.Equal("Sport", Assert.Single(TrackerJson.Deserialize((string)call.Arguments[1]!).Activities).Name);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=backup-reminder]")));
        Assert.Contains("Last backup: Mon 16 Nov 09:30 (today)", cut.Find("[data-testid=backup-status]").TextContent);
        Assert.Equal(Tracker.Now, Saved.LastBackup);
    }

    [Fact]
    public void An_old_backup_is_reminded_with_its_age()
    {
        WithEntry();
        SaveSettings(new BackupSettings { Frequency = BackupFrequency.Weekly, LastBackup = Tracker.Now.AddDays(-9) });

        var cut = Render<SettingsPage>();

        Assert.Contains("Your last backup is 9 days old.", cut.Find("[data-testid=backup-reminder]").TextContent);
    }

    [Fact]
    public void Choosing_every_day_reminds_sooner()
    {
        WithEntry();
        SaveSettings(new BackupSettings { Frequency = BackupFrequency.Weekly, LastBackup = Tracker.Now.AddDays(-2) });
        var cut = Render<SettingsPage>();
        Assert.Empty(cut.FindAll("[data-testid=backup-reminder]"));

        cut.Find("[data-testid=backup-frequency]").Change(nameof(BackupFrequency.Daily));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=backup-reminder]")));
        Assert.Equal(BackupFrequency.Daily, Saved.Frequency);
    }

    [Fact]
    public void An_export_counts_as_a_backup()
    {
        WithEntry();
        var cut = Render<SettingsPage>();

        cut.FindAll("button").First(b => b.TextContent.Contains("Export backup")).Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=backup-reminder]")));
        Assert.Equal("activity-tracker-2026-11-16.json", Saved.LastFile);
    }

    [Fact]
    public void Nothing_to_lose_means_no_reminder()
    {
        var cut = Render<BackupCard>();

        Assert.Empty(cut.FindAll("[data-testid=backup-reminder]"));
        Assert.Contains("No backup yet.", cut.Find("[data-testid=backup-status]").TextContent);
    }

    [Fact]
    public void Android_writes_a_first_backup_to_the_chosen_folder_and_plans_the_next_one()
    {
        BackupFolder.IsSupported = true;
        WithEntry();
        var cut = Render<BackupCard>();
        Assert.Contains("none chosen", cut.Find("[data-testid=backup-folder]").TextContent);

        cut.Find("[data-testid=backup-choose-folder]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Backups", cut.Find("[data-testid=backup-folder]").TextContent));
        var file = Assert.Single(BackupFolder.Files);
        Assert.Equal("activity-tracker-backup-2026-11-16.json", file.Key);
        Assert.Equal("Sport", Assert.Single(TrackerJson.Deserialize(file.Value).Activities).Name);
        Assert.Equal(NextWeek, BackupScheduler.Scheduled[^1]);
        Assert.Empty(cut.FindAll("[data-testid=backup-reminder]"));
        Assert.Contains("Next: Mon 23 Nov", cut.Find("[data-testid=backup-next]").TextContent);
        Assert.Equal("content://tree/backups", Saved.Folder);
    }

    [Fact]
    public void Android_cancelled_folder_picker_changes_nothing()
    {
        BackupFolder.IsSupported = true;
        BackupFolder.NextPick = null;
        var cut = Render<BackupCard>();

        cut.Find("[data-testid=backup-choose-folder]").Click();

        Assert.Empty(BackupFolder.Files);
        Assert.Null(Saved.Folder);
    }

    [Fact]
    public void Android_shows_why_a_backup_failed()
    {
        BackupFolder.IsSupported = true;
        BackupFolder.Failure = new BackupFolderException("The backup folder can no longer be used. Choose it again.");
        WithEntry();
        var cut = Render<BackupCard>();

        cut.Find("[data-testid=backup-choose-folder]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Choose it again", cut.Find("[data-testid=backup-error]").TextContent));
        Assert.NotEmpty(cut.FindAll("[data-testid=backup-reminder]"));
        Assert.Null(Saved.LastBackup);
        Assert.Equal(Tracker.Now.AddHours(6), BackupScheduler.Scheduled[^1]); // retried later, not in a loop
    }

    [Fact]
    public async Task Android_app_start_writes_the_backup_when_due()
    {
        BackupFolder.IsSupported = true;
        WithEntry();
        SaveSettings(new BackupSettings { Folder = "content://tree/backups", FolderName = "Backups", LastBackup = Tracker.Now.AddDays(-8) });

        await Backups.StartAsync();

        Assert.True(BackupFolder.Files.ContainsKey("activity-tracker-backup-2026-11-16.json"));
        Assert.Equal(Tracker.Now, Saved.LastBackup);
        Assert.Equal(NextWeek, BackupScheduler.Scheduled[^1]);
    }

    [Fact]
    public async Task Web_app_start_writes_nothing_and_plans_nothing()
    {
        WithEntry();

        await Backups.StartAsync();

        Assert.Empty(BackupFolder.Files);
        Assert.Equal([null], BackupScheduler.Scheduled);
    }

    [Fact]
    public async Task Background_backup_uses_the_saved_data_and_keeps_the_last_files()
    {
        var storage = new MemoryKeyValueStorage();
        var tracker = new TrackerService(new KeyValueTrackerStore(storage), Time);
        await tracker.EnsureLoadedAsync();
        await tracker.SaveActivityAsync(Check("Saved"));
        var folder = new FakeBackupFolder { IsSupported = true };
        for (var i = 1; i <= BackupPlan.KeepFiles; i++)
        {
            folder.Files[BackupPlan.FileName(Today.AddDays(-7 * i))] = "{}";
        }

        folder.Files["my-notes.txt"] = "keep me";
        var runner = new BackupRunner(storage, folder);
        await runner.SaveAsync(new BackupSettings { Folder = "tree", LastBackup = Tracker.Now.AddDays(-7) });

        var next = await runner.RunIfDueAsync(Tracker.Now);

        Assert.Contains("Saved", folder.Files[BackupPlan.FileName(Today)]);
        Assert.Equal(BackupPlan.KeepFiles + 1, folder.Files.Count); // the oldest backup went, the notes stayed
        Assert.False(folder.Files.ContainsKey(BackupPlan.FileName(Today.AddDays(-7 * BackupPlan.KeepFiles))));
        Assert.Equal(NextWeek, next);

        // Run again the same day: nothing more to do.
        folder.Files.Clear();
        Assert.Equal(NextWeek, await runner.RunIfDueAsync(Tracker.Now.AddHours(1)));
        Assert.Empty(folder.Files);
    }
}
