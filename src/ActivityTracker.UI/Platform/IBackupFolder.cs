namespace ActivityTracker.UI.Platform;

/// <summary>The folder for backup files: <paramref name="Id"/> is the platform's reference to it, <paramref name="Name"/> is shown.</summary>
public sealed record BackupFolderChoice(string Id, string Name);

/// <summary>
/// A folder outside the app where backup files are written on their own (#45), and kept when the app is uninstalled
/// (#128): on Android, Documents/Activity Tracker in the phone storage. The browser cannot write files without the user,
/// so it has none (<see cref="NoBackupFolder"/>): the app reminds and downloads instead.
/// </summary>
public interface IBackupFolder
{
    /// <summary>True when backups can be written to a folder without the user.</summary>
    bool IsSupported { get; }

    /// <summary>The folder backups go to; null where there is none.</summary>
    BackupFolderChoice? Default { get; }

    /// <summary>Asks for the access the folder needs, if any (older Android versions); called while the user is there.</summary>
    Task RequestAccessAsync();

    /// <summary>Writes (or replaces) a file in the folder.</summary>
    /// <exception cref="BackupFolderException">The folder is gone or no longer allowed.</exception>
    Task WriteAsync(string folder, string fileName, string content);

    /// <summary>Names of the files in the folder.</summary>
    Task<IReadOnlyList<string>> ListAsync(string folder);

    Task DeleteAsync(string folder, string fileName);
}

/// <summary>The backup folder cannot be written; the message is shown to the user.</summary>
public sealed class BackupFolderException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>No folder: backups are downloads started by the user (web app).</summary>
public sealed class NoBackupFolder : IBackupFolder
{
    public bool IsSupported => false;

    public BackupFolderChoice? Default => null;

    public Task RequestAccessAsync() => Task.CompletedTask;

    public Task WriteAsync(string folder, string fileName, string content) =>
        throw new NotSupportedException("This platform cannot write backup files on its own.");

    public Task<IReadOnlyList<string>> ListAsync(string folder) => Task.FromResult<IReadOnlyList<string>>([]);

    public Task DeleteAsync(string folder, string fileName) => Task.CompletedTask;
}

/// <summary>Lets the OS wake the app for the next automatic backup (Android alarm); the browser has none.</summary>
public interface IBackupScheduler
{
    /// <summary>Plans the next background backup; null cancels it.</summary>
    Task ScheduleAsync(DateTime? at);
}

public sealed class NoBackupScheduler : IBackupScheduler
{
    public Task ScheduleAsync(DateTime? at) => Task.CompletedTask;
}
