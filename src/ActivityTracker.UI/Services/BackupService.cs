using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.UI.Services;

/// <summary>
/// Automatic backups (#45). Where the platform has a backup folder (Android), a file in the export format is written
/// there on schedule, by the app when it opens and by an OS alarm while it is closed. Without one (web app), the
/// schedule is a reminder in Settings and "Back up now" downloads the file.
/// </summary>
public sealed class BackupService(
    TrackerService tracker,
    IKeyValueStorage storage,
    IBackupFolder folder,
    IBackupScheduler scheduler,
    IFileExporter exporter,
    IDiagnosticLog? log = null)
{
    private readonly BackupRunner _runner = new(storage, folder, log);
    private DateTime? _scheduled;
    private bool _started;

    public event Action? Changed;

    /// <summary>True when backups can be written to a folder without the user (Android).</summary>
    public bool CanWriteToFolder => folder.IsSupported;

    public BackupSettings Settings { get; private set; } = new();

    public bool IsWorking { get; private set; }

    /// <summary>Days since the last backup or export; null when there was none.</summary>
    public int? DaysSince => BackupPlan.DaysSince(Settings, tracker.Today);

    /// <summary>True when Settings should remind to back up (there is something to lose and the last backup is old).</summary>
    public bool IsOld => HasData && BackupPlan.IsOld(Settings, tracker.Today);

    /// <summary>Day of the next automatic backup; null when they are off or no folder is chosen.</summary>
    public DateOnly? NextDue => BackupPlan.DueDate(Settings, tracker.Today);

    private bool HasData => tracker.Entries.Count > 0 || tracker.Tasks.Count > 0;

    /// <summary>Loads the settings, writes a backup if one is due and plans the next one. Safe to call more than once.</summary>
    public async Task StartAsync()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        try
        {
            await ReloadAsync();
            if (CanWriteToFolder && BackupPlan.IsDue(Settings, tracker.Now) && HasData)
            {
                await RunAsync(() => _runner.WriteAsync(Settings, tracker.Export(), tracker.Now));
            }

            await ScheduleAsync();
        }
        catch (Exception ex)
        {
            // Started in the background: a storage problem must not break the app (Settings shows the backup state).
            Console.Error.WriteLine($"Backup check failed: {ex.Message}");
            log?.Warn("backup", "Backup check at start failed", ex);
        }
    }

    /// <summary>Reads the settings again (the background backup may have changed them).</summary>
    public async Task ReloadAsync()
    {
        Settings = await _runner.LoadAsync();
        Changed?.Invoke();
    }

    /// <summary>Writes a backup to the folder when one is chosen, otherwise downloads / shares it.</summary>
    public async Task BackUpNowAsync()
    {
        await ReloadAsync();
        if (Settings.Folder is not null && CanWriteToFolder)
        {
            await RunAsync(() => _runner.WriteAsync(Settings, tracker.Export(), tracker.Now));
            await ScheduleAsync();
            return;
        }

        var name = BackupPlan.FileName(tracker.Today);
        await exporter.ExportAsync(name, "application/json", tracker.Export());
        await RecordExportAsync(name);
        log?.Info("backup", $"Backup downloaded / shared: {name}");
    }

    /// <summary>An export saved the data elsewhere: it counts as a backup for the reminder.</summary>
    public async Task RecordExportAsync(string fileName)
    {
        Settings = await _runner.LoadAsync();
        Settings.LastBackup = tracker.Now;
        Settings.LastFile = fileName;
        await SaveAsync();
    }

    /// <summary>Lets the user choose the folder, then writes a first backup there to check it works. False when cancelled.</summary>
    public async Task<bool> ChooseFolderAsync()
    {
        if (!CanWriteToFolder || await folder.PickAsync() is not { } choice)
        {
            return false;
        }

        await ReloadAsync();
        Settings.Folder = choice.Id;
        Settings.FolderName = choice.Name;
        Settings.LastError = null;
        log?.Info("backup", "Backup folder chosen");
        if (Settings.Frequency == BackupFrequency.Off)
        {
            Settings.Frequency = BackupFrequency.Weekly;
        }

        await RunAsync(() => _runner.WriteAsync(Settings, tracker.Export(), tracker.Now));
        await ScheduleAsync();
        return true;
    }

    /// <summary>Stops writing to the folder (the files already there are kept).</summary>
    public async Task ForgetFolderAsync()
    {
        await ReloadAsync();
        Settings.Folder = null;
        Settings.FolderName = null;
        Settings.LastError = null;
        log?.Info("backup", "Backup folder forgotten");
        await SaveAsync();
        await ScheduleAsync();
    }

    public async Task SetFrequencyAsync(BackupFrequency frequency)
    {
        await ReloadAsync();
        Settings.Frequency = frequency;
        log?.Info("backup", $"Automatic backups: {frequency}");
        await SaveAsync();
        await ScheduleAsync();
    }

    private async Task SaveAsync()
    {
        await _runner.SaveAsync(Settings);
        Changed?.Invoke();
    }

    private async Task RunAsync(Func<Task<BackupSettings>> write)
    {
        IsWorking = true;
        Changed?.Invoke();
        try
        {
            Settings = await write();
        }
        finally
        {
            IsWorking = false;
            Changed?.Invoke();
        }
    }

    private async Task ScheduleAsync()
    {
        try
        {
            var next = CanWriteToFolder ? BackupPlan.NextRun(Settings, tracker.Now) : null;
            await scheduler.ScheduleAsync(next);
            if (CanWriteToFolder && next != _scheduled)
            {
                _scheduled = next;
                log?.Info("backup", next is { } at ? $"Next automatic backup {at:yyyy-MM-dd HH:mm} (local time)" : "No automatic backup planned");
            }
        }
        catch (Exception ex)
        {
            // The backup runs the next time the app opens instead.
            Console.Error.WriteLine($"Backup scheduling failed: {ex.Message}");
            log?.Warn("backup", "Backup scheduling failed", ex);
        }
    }
}
