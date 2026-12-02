using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Backups (#45, #128): download and upload on the web, Documents/Activity Tracker and its schedule on Android.</summary>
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
    public void Web_warns_about_an_old_backup_and_backup_now_downloads_it()
    {
        WithEntry();
        var cut = Render<SettingsPage>();

        Assert.Contains("No backup yet", cut.Find("[data-testid=backup-status]").TextContent);
        Assert.Contains("backup-old", cut.Find("[data-testid=backup-status]").ClassName);
        Assert.Empty(cut.FindAll("[data-testid=backup-auto]")); // a browser cannot back up on its own

        cut.Find("[data-testid=backup-now]").Click();

        var call = JSInterop.VerifyInvoke("tracker.download");
        Assert.Equal("activity-tracker-backup-2026-11-16.json", call.Arguments[0]);
        Assert.Equal("Sport", Assert.Single(TrackerJson.Deserialize((string)call.Arguments[1]!).Activities).Name);
        cut.WaitForAssertion(() => Assert.Contains("Last backup: Mon 16 Nov 09:30 (today)", cut.Find("[data-testid=backup-status]").TextContent));
        Assert.DoesNotContain("backup-old", cut.Find("[data-testid=backup-status]").ClassName);
        Assert.Equal(Tracker.Now, Saved.LastBackup);
    }

    [Fact]
    public void An_old_backup_shows_its_age_as_a_warning()
    {
        WithEntry();
        SaveSettings(new BackupSettings { Frequency = BackupFrequency.Weekly, LastBackup = Tracker.Now.AddDays(-9) });

        var cut = Render<SettingsPage>();

        Assert.Contains("(9 days ago)", cut.Find("[data-testid=backup-status]").TextContent);
        Assert.Contains("backup-old", cut.Find("[data-testid=backup-status]").ClassName);
    }

    [Fact]
    public void Nothing_to_lose_means_no_warning()
    {
        var cut = Render<BackupCard>();

        Assert.DoesNotContain("backup-old", cut.Find("[data-testid=backup-status]").ClassName);
        Assert.Contains("No backup yet", cut.Find("[data-testid=backup-status]").TextContent);
    }

    [Fact]
    public void Restore_backup_replaces_the_data_and_refuses_an_invalid_file()
    {
        Add(Check("Mine"));
        var other = new TrackerService(new InMemoryTrackerStore(), Time);
        Sync(other.SaveActivityAsync(Check("Imported")));
        var cut = Render<BackupCard>();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("{oops", "bad.json"));
        cut.WaitForAssertion(() => Assert.Contains("not a valid", cut.Find("[data-testid=restore-error]").TextContent));
        Assert.Equal("Mine", Assert.Single(Tracker.Activities).Name);

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(other.Export(), "backup.json"));
        cut.WaitForAssertion(() => Assert.Equal("Imported", Assert.Single(Tracker.Activities).Name));
        Assert.Empty(cut.FindAll("[data-testid=restore-error]"));
    }

    [Fact]
    public void Android_backs_up_to_documents_on_its_own_and_the_toggle_turns_it_off()
    {
        BackupFolder.IsSupported = true;
        WithEntry();
        var cut = Render<BackupCard>();

        Assert.Equal("Documents/Activity Tracker", cut.Find("[data-testid=backup-folder]").TextContent);
        Assert.True(cut.Find("[data-testid=backup-auto]").HasAttribute("checked"));
        Assert.Equal("documents", Saved.Folder ?? Backups.Settings.Folder);

        cut.Find("[data-testid=backup-now]").Click();

        cut.WaitForAssertion(() => Assert.Contains("(today)", cut.Find("[data-testid=backup-status]").TextContent));
        var file = Assert.Single(BackupFolder.Files);
        Assert.Equal("activity-tracker-backup-2026-11-16.json", file.Key);
        Assert.Equal("Sport", Assert.Single(TrackerJson.Deserialize(file.Value).Activities).Name);
        Assert.Equal(1, BackupFolder.AccessRequests);
        Assert.Equal(NextWeek, BackupScheduler.Scheduled[^1]);

        cut.Find("[data-testid=backup-auto]").Change(false);

        cut.WaitForAssertion(() => Assert.Equal(BackupFrequency.Off, Saved.Frequency));
        Assert.Null(BackupScheduler.Scheduled[^1]);
        Assert.False(cut.Find("[data-testid=backup-auto]").HasAttribute("checked"));
    }

    [Fact]
    public void Android_moves_a_folder_chosen_before_to_documents()
    {
        BackupFolder.IsSupported = true;
        SaveSettings(new BackupSettings { Folder = "content://tree/old", FolderName = "Download/Backups", LastError = "Choose it again." });

        var cut = Render<BackupCard>();

        Assert.Equal("Documents/Activity Tracker", cut.Find("[data-testid=backup-folder]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=backup-error]"));
        Assert.Equal("documents", Backups.Settings.Folder);
    }

    [Fact]
    public void Android_shows_why_a_backup_failed()
    {
        BackupFolder.IsSupported = true;
        BackupFolder.Failure = new BackupFolderException("Allow Activity Tracker to use the storage, then tap Backup now.");
        WithEntry();
        var cut = Render<BackupCard>();

        cut.Find("[data-testid=backup-now]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Allow Activity Tracker", cut.Find("[data-testid=backup-error]").TextContent));
        Assert.Null(Saved.LastBackup);
        Assert.Equal(Tracker.Now.AddHours(6), BackupScheduler.Scheduled[^1]); // retried later, not in a loop
    }
    [Fact]
    public async Task Android_app_start_writes_the_backup_when_due()
    {
        BackupFolder.IsSupported = true;
        WithEntry();
        SaveSettings(new BackupSettings { LastBackup = Tracker.Now.AddDays(-8) });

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
        await runner.SaveAsync(new BackupSettings { LastBackup = Tracker.Now.AddDays(-7) });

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
