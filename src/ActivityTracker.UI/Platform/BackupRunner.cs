using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Services;

namespace ActivityTracker.UI.Platform;

/// <summary>
/// Writes backup files to the chosen folder and records the result in the backup settings. Used by the app while it
/// is open (<see cref="Services.BackupService"/>) and by the OS while it is closed (Android alarm).
/// </summary>
public sealed class BackupRunner(IKeyValueStorage storage, IBackupFolder folder, IDiagnosticLog? log = null)
{
    public const string SettingsKey = "activity-tracker:backup";

    /// <summary>
    /// The saved settings, always with the platform's folder (#128): a folder chosen in an older version (Storage Access
    /// Framework) is replaced by it, and so is "none chosen".
    /// </summary>
    public async Task<BackupSettings> LoadAsync()
    {
        var settings = BackupPlan.ParseSettings(await storage.GetAsync(SettingsKey));
        if (folder.Default is { } target && settings.Folder != target.Id)
        {
            settings.Folder = target.Id;
            settings.FolderName = target.Name;
            settings.LastError = null;
            settings.LastAttempt = null;
        }

        return settings;
    }

    public Task SaveAsync(BackupSettings settings) => storage.SetAsync(SettingsKey, BackupPlan.FormatSettings(settings));

    /// <summary>
    /// Writes today's backup file to the folder (replacing today's if any), then deletes the oldest ones. Failures are
    /// recorded in <see cref="BackupSettings.LastError"/>, never thrown.
    /// </summary>
    public async Task<BackupSettings> WriteAsync(BackupSettings settings, string content, DateTime now)
    {
        if (settings.Folder is not { } target)
        {
            throw new InvalidOperationException("Choose a backup folder first.");
        }

        var name = BackupPlan.FileName(DateOnly.FromDateTime(now));
        settings.LastAttempt = now;
        try
        {
            await folder.WriteAsync(target, name, content);
            settings.LastBackup = now;
            settings.LastFile = name;
            settings.LastError = null;
            log?.Info("backup", $"Backup written: {name}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            settings.LastError = ex is BackupFolderException ? ex.Message : $"The backup could not be written: {ex.Message}";
            log?.Warn("backup", $"Backup {name} failed", ex);
        }

        await SaveAsync(settings);
        if (settings.LastError is null)
        {
            await PruneAsync(target);
        }

        return settings;
    }

    /// <summary>
    /// Writes a backup when one is due (see <see cref="BackupPlan.IsDue"/>), from the saved data. Returns when to run
    /// again (null: automatic backups are off).
    /// </summary>
    public async Task<DateTime?> RunIfDueAsync(DateTime now)
    {
        var settings = await LoadAsync();
        if (BackupPlan.IsDue(settings, now) && await SavedDataAsync() is { } content)
        {
            settings = await WriteAsync(settings, content, now);
        }

        return BackupPlan.NextRun(settings, now);
    }

    /// <summary>The saved data in the export format (upgraded like an import would), or null when there is none.</summary>
    private async Task<string?> SavedDataAsync()
    {
        var json = await storage.GetAsync(KeyValueTrackerStore.Key);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return TrackerJson.Serialize(TrackerJson.Deserialize(json));
        }
        catch (FormatException)
        {
            return json; // unreadable by this version: still worth keeping as it is
        }
    }

    private async Task PruneAsync(string target)
    {
        try
        {
            foreach (var old in BackupPlan.FilesToDelete(await folder.ListAsync(target)))
            {
                await folder.DeleteAsync(target, old);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Old files stay: the backup itself was written.
            log?.Warn("backup", "Old backups could not be deleted", ex);
        }
    }
}
