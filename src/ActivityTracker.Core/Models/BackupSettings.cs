namespace ActivityTracker.Core.Models;

/// <summary>How often a backup file is written.</summary>
public enum BackupFrequency
{
    Off,
    Daily,
    Weekly,
}

/// <summary>
/// Automatic backups of this device (#45). Kept apart from <see cref="TrackerData"/> (its own storage key): the folder
/// belongs to this device, so a backup imported elsewhere must not bring it along.
/// </summary>
public sealed class BackupSettings
{
    public BackupFrequency Frequency { get; set; } = BackupFrequency.Weekly;

    /// <summary>Platform id of the chosen folder (a Storage Access Framework tree URI on Android). Null: none chosen.</summary>
    public string? Folder { get; set; }

    /// <summary>Name of the folder shown to the user, e.g. "Download" or "My Drive".</summary>
    public string? FolderName { get; set; }

    /// <summary>Last time the data was saved outside the app: a backup file written, or an export.</summary>
    public DateTime? LastBackup { get; set; }

    /// <summary>File name of <see cref="LastBackup"/>.</summary>
    public string? LastFile { get; set; }

    /// <summary>Why the last automatic backup failed; cleared by the next one that works.</summary>
    public string? LastError { get; set; }

    /// <summary>When <see cref="LastError"/> happened, so a failing backup is not retried in a loop.</summary>
    public DateTime? LastAttempt { get; set; }
}
