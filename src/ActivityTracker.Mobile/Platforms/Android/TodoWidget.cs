using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;
using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Text;
using Android.Text.Style;
using Android.Widget;
using Microsoft.Extensions.DependencyInjection;
using Color = Android.Graphics.Color;

namespace ActivityTracker.Mobile;

// Android 12+ gets the items in the update itself (RemoteCollectionItems); before, from a RemoteViewsService, deprecated
// since (and converted in the background on Android 15+, which held the updates back).
#pragma warning disable CA1422

/// <summary>
/// A to-do list on the phone's home screen (#341): Today unless another list is picked with ‹ ›, its items (a tap
/// checks one, through the app's own <see cref="TrackerService"/>), the name opening the list in the app and + opening
/// it to add. The app refreshes it after each change (<see cref="Refresh"/>).
/// </summary>
[BroadcastReceiver(Label = "To-do list", Exported = true)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/todo_widget_info")]
public class TodoWidget : AppWidgetProvider
{
    private const string Prev = "com.titimichon.activitytracker.widget.PREV";
    private const string Next = "com.titimichon.activitytracker.widget.NEXT";
    private const string Toggle = "com.titimichon.activitytracker.widget.TOGGLE";
    internal const string TaskExtra = "task";
    private const string Preferences = "todo-widget";

    /// <summary>Asks every to-do widget to show the data again (after a change in the app).</summary>
    public static void Refresh(Context context)
    {
        var manager = AppWidgetManager.GetInstance(context);
        var ids = manager?.GetAppWidgetIds(new ComponentName(context, Java.Lang.Class.FromType(typeof(TodoWidget))));
        if (manager is null || ids is not { Length: > 0 })
        {
            return;
        }

        foreach (var id in ids)
        {
            Draw(context, manager, id);
        }

        if (!OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            manager.NotifyAppWidgetViewDataChanged(ids, Resource.Id.widget_items);
        }
    }

    public override void OnUpdate(Context? context, AppWidgetManager? manager, int[]? ids)
    {
        if (context is null || manager is null || ids is null)
        {
            return;
        }

        foreach (var id in ids)
        {
            Draw(context, manager, id);
        }

        if (!OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            manager.NotifyAppWidgetViewDataChanged(ids, Resource.Id.widget_items);
        }
    }

    public override void OnDeleted(Context? context, int[]? ids)
    {
        var editor = context?.GetSharedPreferences(Preferences, FileCreationMode.Private)?.Edit();
        foreach (var id in ids ?? [])
        {
            editor?.Remove(Key(id));
        }

        editor?.Apply();
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        base.OnReceive(context, intent);
        if (context is null || intent?.Action is not (Prev or Next or Toggle))
        {
            return;
        }

        var id = intent.GetIntExtra(AppWidgetManager.ExtraAppwidgetId, AppWidgetManager.InvalidAppwidgetId);
        if (intent.Action is Prev or Next)
        {
            Switch(context, id, intent.Action == Next ? 1 : -1);
            Refresh(context);
            return;
        }

        if (Guid.TryParse(intent.GetStringExtra(TaskExtra), out var taskId))
        {
            var done = GoAsync();
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    var tracker = Tracker();
                    await tracker.EnsureLoadedAsync();
                    if (tracker.GetTask(taskId) is { } task && !tracker.ListOf(task).Locked)
                    {
                        await tracker.SetTaskDoneAsync(taskId, !task.IsDone);
                    }
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Warn("ActivityTracker", $"Widget check failed: {ex}");
                }
                finally
                {
                    Refresh(context);
                    done?.Finish();
                }
            });
        }
    }

    /// <summary>The app's data, read from its file: what the widget shows.</summary>
    internal static TrackerData Data(Context context)
    {
        var path = new FileKeyValueStorage(context.FilesDir!.AbsolutePath).PathFor(KeyValueTrackerStore.Key);
        return TrackerJson.Deserialize(File.Exists(path) ? File.ReadAllText(path) : null);
    }

    /// <summary>The list a widget shows: the one picked, Today when none or when it's gone.</summary>
    internal static TodoList ListOf(Context context, TrackerData data, int id)
    {
        var lists = TodoLists.All(data.Lists).Where(l => !l.IsRoutine).ToList();
        var saved = context.GetSharedPreferences(Preferences, FileCreationMode.Private)?.GetString(Key(id), null);
        return lists.FirstOrDefault(l => l.Id.ToString() == saved) ?? lists[0];
    }

    internal static IReadOnlyList<TaskItem> Items(TrackerData data, TodoList list) =>
        TodoLists.Items(data.Tasks, list.Id, DateOnly.FromDateTime(DateTime.Now));

    private static TrackerService Tracker() =>
        IPlatformApplication.Current!.Services.GetRequiredService<TrackerService>();

    private static string Key(int id) => $"list-{id}";

    private static void Switch(Context context, int id, int step)
    {
        var data = Data(context);
        var lists = TodoLists.All(data.Lists).Where(l => !l.IsRoutine).ToList();
        var index = lists.FindIndex(l => l.Id == ListOf(context, data, id).Id);
        var next = lists[(index + step + lists.Count) % lists.Count];
        context.GetSharedPreferences(Preferences, FileCreationMode.Private)?.Edit()?.PutString(Key(id), next.Id.ToString())?.Apply();
    }

    private static void Draw(Context context, AppWidgetManager manager, int id)
    {
        var data = Data(context);
        var list = ListOf(context, data, id);
        var items = Items(data, list);
        var views = new RemoteViews(context.PackageName, Resource.Layout.todo_widget);

        views.SetTextViewText(Resource.Id.widget_title, (list.Icon is { Length: > 0 } icon ? $"{icon} " : "") + list.Name);
        views.SetTextViewText(Resource.Id.widget_count, items.Count == 0 ? "" : $"{items.Count(t => t.IsDone)} / {items.Count}");
        views.SetViewVisibility(Resource.Id.widget_add, list.Locked ? Android.Views.ViewStates.Gone : Android.Views.ViewStates.Visible);

        var open = ActivityTracker.UI.Pages.TodoListPage.Href(list.Id);
        views.SetOnClickPendingIntent(Resource.Id.widget_title, OpenApp(context, id * 4, open));
        views.SetOnClickPendingIntent(Resource.Id.widget_add, OpenApp(context, (id * 4) + 1, open));
        views.SetOnClickPendingIntent(Resource.Id.widget_prev, Broadcast(context, id, Prev, PendingIntentFlags.Immutable));
        views.SetOnClickPendingIntent(Resource.Id.widget_next, Broadcast(context, id, Next, PendingIntentFlags.Immutable));

        // The items, in the update on Android 12+, else from TodoWidgetService; a tap fills in the item's id (so this one
        // stays mutable).
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            var rows = new RemoteViews.RemoteCollectionItems.Builder().SetHasStableIds(false).SetViewTypeCount(1);
            for (var i = 0; i < items.Count; i++)
            {
                rows.AddItem(i, Row(context, items[i]));
            }

            views.SetRemoteAdapter(Resource.Id.widget_items, rows.Build());
        }
        else
        {
            var adapter = new Intent(context, typeof(TodoWidgetService)).PutExtra(AppWidgetManager.ExtraAppwidgetId, id);
            adapter.SetData(Android.Net.Uri.Parse(adapter.ToUri(IntentUriType.Scheme)));
            views.SetRemoteAdapter(Resource.Id.widget_items, adapter);
        }

        views.SetEmptyView(Resource.Id.widget_items, Resource.Id.widget_empty);
        views.SetPendingIntentTemplate(Resource.Id.widget_items, Broadcast(context, id, Toggle,
            OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0));

        manager.UpdateAppWidget(id, views);
    }

    /// <summary>One row: ☐ or ☑ and its title, crossed out once checked; a tap gives its id to the toggle.</summary>
    internal static RemoteViews Row(Context context, TaskItem item)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.todo_widget_item);
        var text = new SpannableString($"{(item.IsDone ? "☑" : "☐")}  {item.Title}");
        if (item.IsDone)
        {
            text.SetSpan(new StrikethroughSpan(), 3, text.Length(), SpanTypes.ExclusiveExclusive);
        }

        views.SetTextViewText(Resource.Id.widget_item, text);
        var color = context.Resources!.GetColor(item.IsDone ? Resource.Color.widget_muted : Resource.Color.widget_text, context.Theme);
        views.SetTextColor(Resource.Id.widget_item, new Color(color));
        views.SetOnClickFillInIntent(Resource.Id.widget_item, new Intent().PutExtra(TaskExtra, item.Id.ToString()));
        return views;
    }

    private static PendingIntent OpenApp(Context context, int request, string route)
    {
        var intent = new Intent(context, typeof(MainActivity))
            .SetAction(Intent.ActionView)
            .PutExtra(MainActivity.RouteExtra, route)
            .AddFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop);
        return PendingIntent.GetActivity(context, request, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private static PendingIntent Broadcast(Context context, int id, string action, PendingIntentFlags flags)
    {
        var intent = new Intent(context, typeof(TodoWidget)).SetAction(action).PutExtra(AppWidgetManager.ExtraAppwidgetId, id);
        var request = (id * 4) + (action == Prev ? 2 : action == Next ? 3 : 0);
        return PendingIntent.GetBroadcast(context, action == Toggle ? id : request, intent, flags | PendingIntentFlags.UpdateCurrent)!;
    }
}

/// <summary>The items of a to-do widget (#341), for its list, before Android 12.</summary>
[Service(Permission = "android.permission.BIND_REMOTEVIEWS", Exported = false)]
public class TodoWidgetService : RemoteViewsService
{
    public override IRemoteViewsFactory? OnGetViewFactory(Intent? intent) =>
        new TodoWidgetItems(ApplicationContext!, intent?.GetIntExtra(AppWidgetManager.ExtraAppwidgetId, AppWidgetManager.InvalidAppwidgetId) ?? 0);
}

/// <summary>One row per item: ☐ or ☑ and its title, crossed out once checked.</summary>
public class TodoWidgetItems(Context context, int widgetId) : Java.Lang.Object, RemoteViewsService.IRemoteViewsFactory
{
    private IReadOnlyList<TaskItem> _items = [];

    public int Count => _items.Count;

    public bool HasStableIds => false;

    public RemoteViews? LoadingView => null;

    public int ViewTypeCount => 1;

    public long GetItemId(int position) => position;

    public RemoteViews? GetViewAt(int position) => position < _items.Count
        ? TodoWidget.Row(context, _items[position])
        : new RemoteViews(context.PackageName, Resource.Layout.todo_widget_item);

    public void OnCreate()
    {
    }

    public void OnDataSetChanged()
    {
        try
        {
            var data = TodoWidget.Data(context);
            _items = TodoWidget.Items(data, TodoWidget.ListOf(context, data, widgetId));
        }
        catch (Exception ex)
        {
            Android.Util.Log.Warn("ActivityTracker", $"Widget items failed: {ex}");
            _items = [];
        }
    }

    public void OnDestroy()
    {
    }
}
