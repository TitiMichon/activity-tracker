using ActivityTracker.Mobile.Platform;
using ActivityTracker.UI.Platform;
using Android.App;
using Android.Content;

namespace ActivityTracker.Mobile;

/// <summary>
/// Automatic backups while the app is closed (#45): one Android alarm at the next backup time (at night). When it fires,
/// <see cref="BackupAlarmReceiver"/> runs <see cref="BackupRunner"/> on the saved data, writes the file to the chosen
/// folder and sets the alarm for the next backup.
/// </summary>
public static class BackupAlarms
{
    private const int RequestCode = 4202;

    /// <summary>Sets (or replaces) the backup alarm; null cancels it.</summary>
    public static void Schedule(Context context, DateTime? at)
    {
        if (context.GetSystemService(Context.AlarmService) is not AlarmManager manager)
        {
            return;
        }

        var intent = new Intent(context, typeof(BackupAlarmReceiver));
        var pending = PendingIntent.GetBroadcast(context, RequestCode, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
        if (at is not { } time)
        {
            manager.Cancel(pending);
            return;
        }

        // Inexact and allowed while idle, like the reminders: no exact-alarm permission, a delay does not matter here.
        var millis = new DateTimeOffset(DateTime.SpecifyKind(time, DateTimeKind.Local)).ToUnixTimeMilliseconds();
        manager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, millis, pending);
    }

    /// <summary>Writes the backup when due and plans the next alarm.</summary>
    public static async Task RunAsync(Context context)
    {
        var storage = new FileKeyValueStorage(context.FilesDir!.AbsolutePath);
        var next = await new BackupRunner(storage, new AndroidBackupFolder(context), ReminderAlarms.Log(context)).RunIfDueAsync(TimeProvider.System.GetLocalNow().DateTime);
        Schedule(context, next);
    }

    /// <summary>Runs the backup off the main thread while keeping the receiver alive until it ends.</summary>
    internal static void RunFromReceiver(BroadcastReceiver receiver, Context? context)
    {
        if (context is null)
        {
            return;
        }

        var async = receiver.GoAsync();
        Task.Run(async () =>
        {
            try
            {
                await RunAsync(context);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("ActivityTracker", $"Backup failed: {ex}");
                await ReminderAlarms.Log(context).WriteAsync(Core.Services.DiagnosticLevel.Warning, "backup", "Background backup failed", ex);
            }
            finally
            {
                async?.Finish();
            }
        });
    }
}

/// <summary>Fired by the backup alarm.</summary>
[BroadcastReceiver(Enabled = true, Exported = false)]
public class BackupAlarmReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent) => BackupAlarms.RunFromReceiver(this, context);
}

/// <summary>Alarms are cleared on reboot and app update: plan the backup again (and write it if one was missed).</summary>
[BroadcastReceiver(Enabled = true, Exported = true)]
[IntentFilter([Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced])]
public class BackupRescheduleReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent) => BackupAlarms.RunFromReceiver(this, context);
}
