using ActivityTracker.UI.Platform;

namespace ActivityTracker.Web.Tests;

/// <summary>A backup folder in memory (Documents/Activity Tracker on Android, in tests).</summary>
public sealed class FakeBackupFolder : IBackupFolder
{
    public bool IsSupported { get; set; }

    public BackupFolderChoice? Default => IsSupported ? new("documents", "Documents/Activity Tracker") : null;

    public int AccessRequests { get; private set; }

    public Dictionary<string, string> Files { get; } = [];

    public Exception? Failure { get; set; }

    public Task RequestAccessAsync()
    {
        AccessRequests++;
        return Task.CompletedTask;
    }

    public Task WriteAsync(string folder, string fileName, string content)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Files[fileName] = content;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListAsync(string folder) => Task.FromResult<IReadOnlyList<string>>(Files.Keys.ToList());

    public Task DeleteAsync(string folder, string fileName)
    {
        Files.Remove(fileName);
        return Task.CompletedTask;
    }
}

public sealed class FakeBackupScheduler : IBackupScheduler
{
    public List<DateTime?> Scheduled { get; } = [];

    public Task ScheduleAsync(DateTime? at)
    {
        Scheduled.Add(at);
        return Task.CompletedTask;
    }
}
