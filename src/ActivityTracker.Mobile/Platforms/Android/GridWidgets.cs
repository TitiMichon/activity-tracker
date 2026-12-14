using System.Globalization;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Provider;
using Android.Widget;
using Color = Android.Graphics.Color;

namespace ActivityTracker.Mobile;

/// <summary>
/// The widgets made of circles and tiles (#346): the trackers, today's activities, and the summary of both with the
/// next event (and the time, in <see cref="ClockWidget"/>). A tap on a tracker steps it as in Today's row; a tap on a
/// check activity logs it (or unticks it), on a quantity adds its usual amount (#350), on a scale opens Today to pick its
/// level. Gold stays in the app.
/// </summary>
public abstract class GridWidget : AppWidgetProvider
{
    private const string Step = "com.titimichon.activitytracker.widget.STEP";
    private const string Log = "com.titimichon.activitytracker.widget.LOG";

    /// <summary>Every widget of these kinds, drawn again from <paramref name="data"/>.</summary>
    internal static void RefreshAll(Context context, TrackerService data)
    {
        var manager = AppWidgetManager.GetInstance(context);
        if (manager is null)
        {
            return;
        }

        foreach (var kind in new[] { typeof(TrackersWidget), typeof(ActivitiesWidget), typeof(SummaryWidget), typeof(ClockWidget) })
        {
            var widget = (GridWidget)Activator.CreateInstance(kind)!;
            foreach (var id in manager.GetAppWidgetIds(new ComponentName(context, Java.Lang.Class.FromType(kind))) ?? [])
            {
                manager.UpdateAppWidget(id, widget.Draw(context, manager, id, data));
            }
        }
    }

    public override void OnUpdate(Context? context, AppWidgetManager? manager, int[]? ids)
    {
        if (context is not null)
        {
            WidgetKit.RefreshAll(context);
        }
    }

    public override void OnAppWidgetOptionsChanged(Context? context, AppWidgetManager? manager, int id, Android.OS.Bundle? options)
    {
        if (context is not null)
        {
            WidgetKit.RefreshAll(context); // resized: the cells per row change
        }
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        base.OnReceive(context, intent);
        if (context is null || intent?.Action is not (Step or Log) || !Guid.TryParse(intent.GetStringExtra(WidgetKit.ItemExtra), out var id))
        {
            return;
        }

        var action = intent.Action;
        WidgetKit.Change(this, context, tracker => action == Step ? tracker.StepTrackerAsync(id, +1, wrap: true) : LogAsync(tracker, id));
    }

    /// <summary>
    /// As Today's ✓ button: a check done once a day is unticked, otherwise logged once more; a quantity gets its usual
    /// amount once more (#350: its default value, else the last one).
    /// </summary>
    private static async Task LogAsync(TrackerService tracker, Guid id)
    {
        if (tracker.GetActivity(id) is not { Kind: ActivityKind.Check or ActivityKind.Quantity } activity)
        {
            return;
        }

        var progress = tracker.ProgressOn(activity, tracker.Today);
        if (activity.Kind == ActivityKind.Check && progress is { Required: 1, IsDone: true })
        {
            await tracker.DeleteEntryAsync(tracker.EntriesOn(tracker.Today, id).Last().Id);
        }
        else
        {
            await tracker.LogAsync(id);
        }
    }

    internal abstract RemoteViews Draw(Context context, AppWidgetManager manager, int id, TrackerService data);

    /// <summary>The circles of Today's tracker row.</summary>
    internal List<RemoteViews> Trackers(Context context, TrackerService data)
    {
        var cells = new List<RemoteViews>();
        foreach (var t in data.TrackersOn(data.Today))
        {
            var value = data.TrackerValueOn(t, data.Today);
            var color = WidgetKit.Parse(t.Color, Color.Gray);
            Color? fill = value.IsEmpty ? null : WidgetKit.Parse(TrackerDisplay.Color(t, value), color);
            var (text, mark) = t.Kind switch
            {
                _ when value.IsEmpty => ("", null),
                ActivityKind.Scale => (value.Level?.Icon ?? "", null),
                ActivityKind.Check when value is { Goal: { } times } && value.Total < times => ($"{Format(value.Total)}/{Format(times)}", null),
                ActivityKind.Check => ("✓", null),
                _ => (Format(value.Total), value.LimitReached ? "✕" : value.GoalReached ? "✓" : (string?)null),
            };
            var label = t.ShowIconOnToday && !string.IsNullOrWhiteSpace(t.Icon) ? t.Icon : $"{t.Icon} {t.Name}".Trim();
            var circle = WidgetKit.Circle(context, color, fill, text, mark, data.TrackerDueOn(t, data.Today));
            cells.Add(WidgetKit.Cell(context, circle, label, WidgetKit.Tap(context, GetType(), Step, t.Id)));
        }

        return cells;
    }

    /// <summary>Today's activities (planned, then pinned) as tiles, and how many of the planned ones are done.</summary>
    internal (List<RemoteViews> Cells, int Done, int Planned) Activities(Context context, TrackerService data)
    {
        var cells = new List<RemoteViews>();
        var planned = data.DueOn(data.Today).Where(a => !a.IsTracker).Select(a => a.Id).ToHashSet();
        var done = 0;
        foreach (var a in data.TodayActivities())
        {
            var progress = data.ProgressOn(a, data.Today);
            if (progress.IsDone && planned.Contains(a.Id))
            {
                done++;
            }

            var icon = string.IsNullOrWhiteSpace(a.Icon) ? a.Name[..Math.Min(1, a.Name.Length)].ToUpperInvariant() : a.Icon;
            var count = progress is { Required: > 1, IsDone: false } ? $"{progress.Count}/{progress.Required}" : null;

            // A quantity shows today's total once logged (e.g. 45 for minutes), instead of ✓.
            var total = a.Kind == ActivityKind.Quantity && progress.Count > 0
                ? Format(data.EntriesOn(data.Today, a.Id).Sum(e => e.Value ?? 0))
                : null;
            var tile = WidgetKit.Tile(context, WidgetKit.Parse(a.Color, Color.Gray), icon, progress.IsDone, count, total ?? "✓");

            // A tap logs it, but a scale has a level to pick: in the app.
            var tap = a.Kind == ActivityKind.Scale ? WidgetKit.OpenApp(context, "") : WidgetKit.Tap(context, GetType(), Log, a.Id);
            cells.Add(WidgetKit.Cell(context, tile, a.Name, tap));
        }

        return (cells, done, planned.Count);
    }

    private static string Format(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>The trackers on the home screen (#346), as in Today's row.</summary>
[BroadcastReceiver(Label = "Trackers", Exported = true)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/trackers_widget_info")]
public class TrackersWidget : GridWidget
{
    internal override RemoteViews Draw(Context context, AppWidgetManager manager, int id, TrackerService data)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.trackers_widget);
        var cells = Trackers(context, data);
        WidgetKit.Grid(context, views, Resource.Id.widget_cells, cells, WidgetKit.Columns(manager, id, 5));
        views.SetViewVisibility(Resource.Id.widget_empty, cells.Count == 0 ? Android.Views.ViewStates.Visible : Android.Views.ViewStates.Gone);
        views.SetOnClickPendingIntent(Resource.Id.widget_root, WidgetKit.OpenApp(context, ""));
        return views;
    }
}

/// <summary>Today's activities on the home screen (#346), a tap logs a check.</summary>
[BroadcastReceiver(Label = "Today's activities", Exported = true)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/activities_widget_info")]
public class ActivitiesWidget : GridWidget
{
    internal override RemoteViews Draw(Context context, AppWidgetManager manager, int id, TrackerService data)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.activities_widget);
        var (cells, done, planned) = Activities(context, data);
        WidgetKit.Grid(context, views, Resource.Id.widget_cells, cells, WidgetKit.Columns(manager, id, 4));
        views.SetTextViewText(Resource.Id.widget_count, planned == 0 ? "" : $"{done} / {planned}");
        views.SetViewVisibility(Resource.Id.widget_empty, cells.Count == 0 ? Android.Views.ViewStates.Visible : Android.Views.ViewStates.Gone);
        views.SetOnClickPendingIntent(Resource.Id.widget_header, WidgetKit.OpenApp(context, ""));
        return views;
    }
}

/// <summary>
/// The summary on the home screen (#346): the date, the trackers, today's activities and the next event (a tap opens
/// its day in the calendar).
/// </summary>
[BroadcastReceiver(Label = "Summary", Exported = true)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/summary_widget_info")]
public class SummaryWidget : GridWidget
{
    /// <summary>The time on top (<see cref="ClockWidget"/>).</summary>
    protected virtual bool ShowsClock => false;

    internal override RemoteViews Draw(Context context, AppWidgetManager manager, int id, TrackerService data)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.summary_widget);
        var columns = WidgetKit.Columns(manager, id, 5);
        var trackers = Trackers(context, data);
        var (activities, _, _) = Activities(context, data);
        WidgetKit.Grid(context, views, Resource.Id.summary_trackers, trackers, columns);
        WidgetKit.Grid(context, views, Resource.Id.summary_activities, activities, columns);
        views.SetViewVisibility(Resource.Id.summary_line, trackers.Count > 0 && activities.Count > 0 ? Android.Views.ViewStates.Visible : Android.Views.ViewStates.Gone);

        if (ShowsClock)
        {
            views.SetViewVisibility(Resource.Id.summary_clock, Android.Views.ViewStates.Visible);
            views.SetInt(Resource.Id.summary_date, "setGravity", (int)Android.Views.GravityFlags.Center);
            var alarms = new Intent(AlarmClock.ActionShowAlarms).AddFlags(ActivityFlags.NewTask);
            views.SetOnClickPendingIntent(Resource.Id.summary_clock, PendingIntent.GetActivity(context, 0, alarms, PendingIntentFlags.Immutable));
        }

        views.SetOnClickPendingIntent(Resource.Id.summary_date, WidgetKit.OpenApp(context, ""));

        // The next event, or none: the calendar icon opens its day in the calendar (or the calendar).
        if (EventCalendar.Next(data.Events, data.Now) is var (ev, date))
        {
            var day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            views.SetTextViewText(Resource.Id.summary_event, $"📅  {ev.Title} · {When(date, ev.Time, data.Today)}");
            views.SetOnClickPendingIntent(Resource.Id.summary_event, WidgetKit.OpenApp(context, $"calendar?date={day}&day={day}"));
        }
        else
        {
            views.SetTextViewText(Resource.Id.summary_event, "📅  No events coming");
            views.SetOnClickPendingIntent(Resource.Id.summary_event, WidgetKit.OpenApp(context, "calendar"));
        }

        return views;
    }

    /// <summary>"today 14:00", "tomorrow", "Thu 17 14:00".</summary>
    private static string When(DateOnly date, TimeOnly? time, DateOnly today)
    {
        var day = (date.DayNumber - today.DayNumber) switch
        {
            0 => "today",
            1 => "tomorrow",
            _ => date.ToString("ddd d MMM", CultureInfo.InvariantCulture),
        };
        return time is { } t ? $"{day} {t:HH:mm}" : day;
    }
}

/// <summary>The summary with the time on top (#346), for a home screen made of widgets.</summary>
[BroadcastReceiver(Label = "Summary and clock", Exported = true)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/clock_widget_info")]
public class ClockWidget : SummaryWidget
{
    protected override bool ShowsClock => true;
}
