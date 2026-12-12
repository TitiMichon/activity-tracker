using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Decides which reminders are needed right now: planned activities with a reminder time, and the daily tracker
/// reminder of Settings (#103).
/// </summary>
public static class ReminderCalculator
{
    /// <summary>The id the tracker reminder is notified and logged under (one a day for all the trackers).</summary>
    public static readonly Guid TrackersId = new("7d4f7a52-3c2e-4d0b-9a57-6f1e8b0c1d03");

    /// <summary>
    /// Active activities (not trackers) with a reminder time that has passed today, planned today and not done yet.
    /// </summary>
    public static IReadOnlyList<Activity> Pending(IEnumerable<Activity> activities, IEnumerable<Entry> entries, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);
        var list = entries as IReadOnlyCollection<Entry> ?? entries.ToList();
        var todays = list.Where(e => e.Date == today).ToList();
        return activities
            .Where(a => HasReminder(a) && a.ReminderTime <= time)
            .Where(a => ScheduleCalculator.IsDue(a, today, list))
            .Where(a => !DayProgress.Of(a, todays, today).IsDone)
            .ToList();
    }

    /// <summary>
    /// The next moment strictly after <paramref name="now"/> at which a reminder may be needed: the earliest reminder time
    /// of an active activity planned that day (and, today, not done yet), or the tracker reminder's time when a tracker
    /// may need it. Looks at most <paramref name="days"/> days ahead.
    /// </summary>
    public static DateTime? Next(IEnumerable<Activity> activities, IEnumerable<Entry> entries, DateTime now, TrackerReminderSettings? trackers = null, int days = 31)
    {
        var all = activities.ToList();
        var entryList = entries as IReadOnlyCollection<Entry> ?? entries.ToList();
        var today = DateOnly.FromDateTime(now);
        var todays = entryList.Where(e => e.Date == today).ToList();
        var withReminder = all.Where(HasReminder).ToList();

        DateTime? next = null;
        for (var day = today; day <= today.AddDays(days); day = day.AddDays(1))
        {
            var times = withReminder
                .Where(a => ScheduleCalculator.IsDue(a, day, entryList))
                .Where(a => day != today || !DayProgress.Of(a, todays, day).IsDone)
                .Select(a => day.ToDateTime(a.ReminderTime!.Value))
                .Where(at => at > now)
                .ToList();
            if (times.Count > 0)
            {
                next = times.Min();
                break;
            }
        }

        var tracker = NextTrackers(all, entryList, trackers, now);
        return next is null ? tracker : tracker is null ? next : next < tracker ? next : tracker;
    }

    /// <summary>Notification text, e.g. "Water: 3 / 8 today".</summary>
    public static string Message(Activity activity, IEnumerable<Entry> entries, DateOnly today)
    {
        var progress = DayProgress.Of(activity, entries, today);
        return progress.Required > 1
            ? $"{activity.Icon} {activity.Name}: {progress.Count} / {progress.Required} today"
            : $"{activity.Icon} {activity.Name} is planned today and not done yet";
    }

    // ---------- Trackers (#103) ----------

    /// <summary>Time of the daily tracker reminder; null when it is off.</summary>
    public static TimeOnly? TrackerTime(TrackerReminderSettings? settings) => settings switch
    {
        null or { Enabled: false } => null,
        { Mode: TrackerReminderMode.AtHour } => new TimeOnly(Math.Clamp(settings.AtHour, 0, 23), 0),
        _ => new TimeOnly(24 - Math.Clamp(settings.HoursBefore, 1, 23), 0),
    };

    /// <summary>
    /// The trackers to remind about now: when the tracker reminder is on and its time has passed today, the active
    /// trackers (started, not paused) with nothing logged today.
    /// </summary>
    public static IReadOnlyList<Activity> PendingTrackers(IEnumerable<Activity> activities, IEnumerable<Entry> entries, TrackerReminderSettings? settings, DateTime now) =>
        TrackerTime(settings) is { } at && at <= TimeOnly.FromDateTime(now)
            ? NotLogged(activities, entries, DateOnly.FromDateTime(now))
            : [];

    /// <summary>"Mood, 💧 Water: nothing logged today".</summary>
    public static string TrackerMessage(IEnumerable<Activity> trackers) =>
        $"{string.Join(", ", trackers.Select(t => string.IsNullOrWhiteSpace(t.Icon) ? t.Name : $"{t.Icon} {t.Name}"))}: nothing logged today";

    /// <summary>Today at the reminder time while a tracker may still need it, otherwise the next day it comes; null when off or no tracker.</summary>
    private static DateTime? NextTrackers(IReadOnlyList<Activity> activities, IReadOnlyCollection<Entry> entries, TrackerReminderSettings? settings, DateTime now)
    {
        if (TrackerTime(settings) is not { } at || !activities.Any(IsActiveTracker))
        {
            return null;
        }

        var today = DateOnly.FromDateTime(now);
        var todayAt = today.ToDateTime(at);
        return todayAt > now && NotLogged(activities, entries, today).Count > 0 ? todayAt : todayAt.AddDays(1);
    }

    private static List<Activity> NotLogged(IEnumerable<Activity> activities, IEnumerable<Entry> entries, DateOnly today)
    {
        var list = entries as IReadOnlyCollection<Entry> ?? entries.ToList();
        var logged = list.Where(e => e.Date == today).Select(e => e.ActivityId).ToHashSet();
        // a scheduled tracker (#155) only on its days
        return activities.Where(a => IsActiveTracker(a) && a.StartDate <= today && !logged.Contains(a.Id)
            && TrackerSchedule.IsDue(a, today, list)).ToList();
    }

    private static bool IsActiveTracker(Activity a) => a is { IsTracker: true, Archived: false };

    private static bool HasReminder(Activity a) => a is { Archived: false, IsTracker: false, ReminderTime: not null };
}
