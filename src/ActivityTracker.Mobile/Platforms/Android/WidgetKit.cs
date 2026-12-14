using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Graphics;
using Android.Widget;
using Microsoft.Extensions.DependencyInjection;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using Color = Android.Graphics.Color;
using Paint = Android.Graphics.Paint;
using RectF = Android.Graphics.RectF;

namespace ActivityTracker.Mobile;

/// <summary>
/// What the home screen widgets share (#341, #346): the app's data to show, the taps that open the app or change
/// something through the app's own <see cref="TrackerService"/>, and the circles and tiles they draw.
/// </summary>
internal static class WidgetKit
{
    internal const string ItemExtra = "item";
    private static readonly object Gate = new();

    /// <summary>Shows the app's data again in every widget, off the main thread (after each change in the app).</summary>
    public static void RefreshAll(Context context) => Task.Run(() =>
    {
        lock (Gate)
        {
            try
            {
                TodoWidget.Refresh(context);
                var data = Snapshot(context);
                GridWidget.RefreshAll(context, data);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("ActivityTracker", $"Widgets refresh failed: {ex}");
            }
        }
    });

    /// <summary>
    /// A read-only copy of the app's data, from its file: what a widget shows, without waiting for the app to start.
    /// </summary>
    public static TrackerService Snapshot(Context context)
    {
        var path = new FileKeyValueStorage(context.FilesDir!.AbsolutePath).PathFor(KeyValueTrackerStore.Key);
        var json = File.Exists(path) ? File.ReadAllText(path) : null;
        var service = new TrackerService(new InMemoryTrackerStore(json), TimeProvider.System);
        service.EnsureLoadedAsync().GetAwaiter().GetResult(); // in memory: done at once
        return service;
    }

    /// <summary>
    /// Changes something through the app's service (loaded first: the tap may have started the app's process), then lets
    /// the app's Changed event refresh the widgets.
    /// </summary>
    public static void Change(BroadcastReceiver receiver, Context context, Func<TrackerService, Task> change)
    {
        var done = receiver.GoAsync();
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                var tracker = IPlatformApplication.Current!.Services.GetRequiredService<TrackerService>();
                await tracker.EnsureLoadedAsync();
                await change(tracker);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("ActivityTracker", $"Widget tap failed: {ex}");
            }
            finally
            {
                RefreshAll(context);
                done?.Finish();
            }
        });
    }

    /// <summary>Opens the app on <paramref name="route"/> (e.g. "calendar?day=…").</summary>
    public static PendingIntent OpenApp(Context context, string route)
    {
        var intent = new Intent(context, typeof(MainActivity))
            .SetAction(Intent.ActionView)
            .SetData(Android.Net.Uri.Parse($"activitytracker-widget://open/{Uri.EscapeDataString(route)}")) // one intent per route
            .PutExtra(MainActivity.RouteExtra, route)
            .AddFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop);
        return PendingIntent.GetActivity(context, 0, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    /// <summary>A tap that sends <paramref name="action"/> about <paramref name="item"/> to the widget's own receiver.</summary>
    public static PendingIntent Tap(Context context, Type receiver, string action, Guid item)
    {
        var intent = new Intent(context, receiver)
            .SetAction(action)
            .SetData(Android.Net.Uri.Parse($"activitytracker-widget://{action}/{item}")) // one intent per item
            .PutExtra(ItemExtra, item.ToString());
        return PendingIntent.GetBroadcast(context, 0, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    /// <summary>"#4f46e5" as a color, <paramref name="fallback"/> when it isn't one.</summary>
    public static Color Parse(string? hex, Color fallback) =>
        EntryAppearance.IsHexColor(hex) ? Color.ParseColor(hex!.Length == 4 ? $"#{hex[1]}{hex[1]}{hex[2]}{hex[2]}{hex[3]}{hex[3]}" : hex) : fallback;

    /// <summary>
    /// Lays out <paramref name="cells"/> in rows of <paramref name="columns"/> in the container
    /// <paramref name="containerId"/>; the last row is filled with empty cells, so they keep their width.
    /// </summary>
    public static void Grid(Context context, RemoteViews views, int containerId, IReadOnlyList<RemoteViews> cells, int columns)
    {
        views.RemoveAllViews(containerId);
        for (var start = 0; start < cells.Count; start += columns)
        {
            var row = new RemoteViews(context.PackageName, Resource.Layout.widget_row);
            for (var i = start; i < start + columns; i++)
            {
                if (i < cells.Count)
                {
                    row.AddView(Resource.Id.widget_row, cells[i]);
                }
                else
                {
                    var blank = new RemoteViews(context.PackageName, Resource.Layout.widget_cell);
                    blank.SetViewVisibility(Resource.Id.cell_root, Android.Views.ViewStates.Invisible);
                    row.AddView(Resource.Id.widget_row, blank);
                }
            }

            views.AddView(containerId, row);
        }
    }

    /// <summary>One cell: its picture, its label under it, and what a tap does.</summary>
    public static RemoteViews Cell(Context context, Bitmap picture, string label, PendingIntent tap)
    {
        var cell = new RemoteViews(context.PackageName, Resource.Layout.widget_cell);
        cell.SetImageViewBitmap(Resource.Id.cell_image, picture);
        cell.SetTextViewText(Resource.Id.cell_label, label);
        cell.SetContentDescription(Resource.Id.cell_root, label);
        cell.SetOnClickPendingIntent(Resource.Id.cell_root, tap);
        return cell;
    }

    /// <summary>How many cells fit in the widget's width, about 64 dp each.</summary>
    public static int Columns(AppWidgetManager manager, int id, int fallback)
    {
        var width = manager.GetAppWidgetOptions(id)?.GetInt(AppWidgetManager.OptionAppwidgetMinWidth) ?? 0;
        return width <= 0 ? fallback : Math.Clamp(width / 64, 3, 8);
    }

    /// <summary>
    /// A tracker's circle, as in Today's row: filled with <paramref name="fill"/> once logged (else only ringed in its
    /// color), <paramref name="text"/> inside, a small ✓ or ✕ at <paramref name="mark"/>, and an outer ring while due.
    /// </summary>
    public static Bitmap Circle(Context context, Color color, Color? fill, string text, string? mark, bool due)
    {
        var density = context.Resources!.DisplayMetrics!.Density;
        var size = (int)(44 * density);
        var bitmap = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!;
        using var canvas = new Canvas(bitmap);
        var c = size / 2f;
        var radius = c - (4 * density);
        using var paint = new Paint(PaintFlags.AntiAlias);

        if (due)
        {
            paint.SetStyle(Paint.Style.Stroke);
            paint.StrokeWidth = 1.5f * density;
            paint.Color = color;
            canvas.DrawCircle(c, c, c - (1 * density), paint);
        }

        paint.SetStyle(Paint.Style.Fill);
        paint.Color = fill ?? Color.Argb(38, color.R, color.G, color.B);
        canvas.DrawCircle(c, c, radius, paint);
        if (fill is null)
        {
            paint.SetStyle(Paint.Style.Stroke);
            paint.StrokeWidth = 2 * density;
            paint.Color = color;
            canvas.DrawCircle(c, c, radius - density, paint);
        }

        var ink = fill is { } f ? Contrast(f) : color;
        Text(canvas, text, c, c, text.Length > 3 ? 11 * density : 15 * density, ink);
        if (mark is not null)
        {
            Badge(canvas, mark, size - (9 * density), 9 * density, density, ink, fill ?? color);
        }

        return bitmap;
    }

    /// <summary>
    /// An activity's tile: a rounded square in a light tint of its color with its icon, or full once done for the day
    /// with ✓; <paramref name="count"/> ("1/2") at the bottom when it's done several times a day.
    /// </summary>
    public static Bitmap Tile(Context context, Color color, string icon, bool done, string? count, string doneText = "✓")
    {
        var density = context.Resources!.DisplayMetrics!.Density;
        var size = (int)(44 * density);
        var bitmap = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!;
        using var canvas = new Canvas(bitmap);
        using var paint = new Paint(PaintFlags.AntiAlias);
        var inset = 3 * density;
        var box = new RectF(inset, inset, size - inset, size - inset);
        paint.Color = done ? color : Color.Argb(46, color.R, color.G, color.B);
        canvas.DrawRoundRect(box, 12 * density, 12 * density, paint);
        if (!done)
        {
            paint.SetStyle(Paint.Style.Stroke);
            paint.StrokeWidth = 1.5f * density;
            paint.Color = Color.Argb(140, color.R, color.G, color.B);
            canvas.DrawRoundRect(box, 12 * density, 12 * density, paint);
        }

        var c = size / 2f;
        if (done)
        {
            Text(canvas, doneText, c, c, doneText.Length > 3 ? 12 * density : doneText.Length > 1 ? 15 * density : 20 * density, Contrast(color));
        }
        else
        {
            Text(canvas, icon, c, count is null ? c : c - (4 * density), 18 * density, color);
            if (count is not null)
            {
                Text(canvas, count, c, size - (10 * density), 9 * density, color);
            }
        }

        return bitmap;
    }

    private static void Text(Canvas canvas, string text, float x, float y, float size, Color color)
    {
        using var paint = new Paint(PaintFlags.AntiAlias) { TextSize = size, Color = color, TextAlign = Paint.Align.Center };
        paint.SetTypeface(Typeface.Create(Typeface.Default, TypefaceStyle.Bold));
        var metrics = paint.GetFontMetrics()!;
        canvas.DrawText(text, x, y - ((metrics.Ascent + metrics.Descent) / 2), paint);
    }

    private static void Badge(Canvas canvas, string mark, float x, float y, float density, Color ink, Color back)
    {
        using var paint = new Paint(PaintFlags.AntiAlias) { Color = back };
        canvas.DrawCircle(x, y, 7 * density, paint);
        Text(canvas, mark, x, y, 9 * density, ink);
    }

    /// <summary>Black or white, whichever reads better on <paramref name="back"/>.</summary>
    private static Color Contrast(Color back) =>
        ((0.299 * back.R) + (0.587 * back.G) + (0.114 * back.B)) > 160 ? Color.Black : Color.White;
}
