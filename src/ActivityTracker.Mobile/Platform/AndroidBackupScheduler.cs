using ActivityTracker.UI.Platform;

namespace ActivityTracker.Mobile.Platform;

/// <summary>Android alarm for the next automatic backup, written even when the app is closed.</summary>
public sealed class AndroidBackupScheduler : IBackupScheduler
{
    public Task ScheduleAsync(DateTime? at)
    {
        BackupAlarms.Schedule(global::Android.App.Application.Context, at);
        return Task.CompletedTask;
    }
}
