using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.UI.Services;

/// <summary>
/// Checks every 30 seconds for planned activities whose reminder time has passed and that are not done yet, and for
/// trackers with nothing logged once the tracker reminder's time has passed (#103), and shows an in-app toast plus a
/// system notification (when allowed), once per activity and day (once a day for all the trackers).
/// In the browser this only works while the app is open. Native apps also schedule an OS alarm
/// (<see cref="IReminderScheduler"/>) that posts the system notifications even when the app is closed.
/// </summary>
public sealed class ReminderService(
    TrackerService tracker,
    ToastService toasts,
    INotificationPlatform notifications,
    IKeyValueStorage storage,
    IReminderScheduler scheduler,
    TimeProvider time,
    IDiagnosticLog? log = null) : IDisposable
{
    public const string StorageKey = "activity-tracker:reminded";
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);

    private readonly HashSet<Guid> _sent = [];
    private DateOnly _sentDay;
    private CancellationTokenSource? _loop;
    private DateTime? _scheduled;
    private bool _hasScheduled;

    /// <summary>"granted", "denied", "default" or "unsupported".</summary>
    public async Task<string> PermissionAsync() => await SafeAsync(notifications.PermissionAsync) ?? "unsupported";

    public async Task<string> RequestPermissionAsync() => await SafeAsync(notifications.RequestPermissionAsync) ?? "unsupported";

    public void Start()
    {
        if (_loop is not null)
        {
            return;
        }

        _loop = new CancellationTokenSource();
        tracker.Changed += OnTrackerChanged;
        _ = ScheduleSafelyAsync();
        _ = RunAsync(_loop.Token);
    }

    /// <summary>
    /// Plans the next OS reminder check: right away when a reminder is due now (the background check skips the ones
    /// already notified today), otherwise at the next reminder time.
    /// </summary>
    public async Task ScheduleAsync()
    {
        var next = tracker.PendingReminders().Count > 0 || tracker.PendingTrackerReminders().Count > 0
            ? tracker.Now
            : tracker.NextReminder();
        await scheduler.ScheduleAsync(next);

        // Only when it changes: this runs after every change of the data.
        if (scheduler.NotifiesInBackground && (!_hasScheduled || next != _scheduled))
        {
            _hasScheduled = true;
            _scheduled = next;
            log?.Info("reminders", next is { } at ? $"Next reminder check {at:yyyy-MM-dd HH:mm} (local time)" : "No reminder planned");
        }
    }

    /// <summary>Sends the reminders that are due now. Returns the activities that were reminded.</summary>
    public async Task<IReadOnlyList<Guid>> CheckAsync()
    {
        await LoadSentAsync();
        var sent = new List<Guid>();
        foreach (var activity in tracker.PendingReminders())
        {
            if (!_sent.Add(activity.Id))
            {
                continue;
            }

            var message = ReminderCalculator.Message(activity, tracker.Entries, tracker.Today);
            toasts.Show($"⏰ {message}", duration: TimeSpan.FromSeconds(10));
            if (!scheduler.NotifiesInBackground)
            {
                await SafeAsync(() => notifications.ShowAsync("Reminder", message));
            }

            sent.Add(activity.Id);
        }

        var trackers = tracker.PendingTrackerReminders();
        if (trackers.Count > 0 && _sent.Add(ReminderCalculator.TrackersId))
        {
            var message = ReminderCalculator.TrackerMessage(trackers);
            toasts.Show($"⏰ {message}", duration: TimeSpan.FromSeconds(10));
            if (!scheduler.NotifiesInBackground)
            {
                await SafeAsync(() => notifications.ShowAsync("Reminder", message));
            }

            sent.Add(ReminderCalculator.TrackersId);
        }

        if (sent.Count > 0)
        {
            log?.Info("reminders", $"{sent.Count} reminder(s) shown in the app");
            await SafeAsync(() => storage.SetAsync(StorageKey, ReminderLog.Format(_sentDay, _sent)));
        }

        return sent;
    }

    public void Dispose()
    {
        tracker.Changed -= OnTrackerChanged;
        _loop?.Cancel();
        _loop?.Dispose();
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(CheckInterval, time);
        do
        {
            await CheckSafelyAsync();
        }
        while (await timer.WaitForNextTickAsync(token));
    }

    // A reminder set for a time already passed (and not done) fires right away rather than at the next tick.
    private void OnTrackerChanged()
    {
        _ = CheckSafelyAsync();
        _ = ScheduleSafelyAsync();
    }

    private async Task ScheduleSafelyAsync()
    {
        try
        {
            await ScheduleAsync();
        }
        catch (Exception ex)
        {
            // Background reminders are best effort; the in-app check keeps working.
            Console.Error.WriteLine($"Reminder scheduling failed: {ex.Message}");
            log?.Warn("reminders", "Reminder scheduling failed", ex);
        }
    }

    private async Task CheckSafelyAsync()
    {
        try
        {
            await CheckAsync();
        }
        catch (Exception ex)
        {
            // A failed check must not stop future reminders.
            Console.Error.WriteLine($"Reminder check failed: {ex.Message}");
            log?.Warn("reminders", "Reminder check failed", ex);
        }
    }

    /// <summary>Restores what was already sent today, so reloading the app does not repeat reminders.</summary>
    private async Task LoadSentAsync()
    {
        var today = tracker.Today;
        if (_sentDay == today)
        {
            return;
        }

        _sent.Clear();
        _sentDay = today;
        _sent.UnionWith(ReminderLog.Parse(await SafeAsync(() => storage.GetAsync(StorageKey)), today));
    }

    private static async Task<T?> SafeAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Notifications and storage are best effort.
            return default;
        }
    }

    private static async Task SafeAsync(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Notifications and storage are best effort.
        }
    }
}
