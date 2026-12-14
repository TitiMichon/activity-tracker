using System.Globalization;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using ActivityTracker.UI.Sync;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace ActivityTracker.Web.Tests;

/// <summary>Renders components against an in-memory store and a frozen clock (Monday 16 Nov 2026, 09:30).</summary>
public abstract class WebTestBase : BunitContext
{
    protected static readonly DateOnly Today = new(2026, 11, 16);

    /// <param name="newApp">Start like a new app (nothing saved, so with the Mood tracker) instead of saved data without any activity.</param>
    protected WebTestBase(bool newApp = false)
    {
        Store = newApp ? new InMemoryTrackerStore() : new InMemoryTrackerStore(TrackerJson.Serialize(new TrackerData()));
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        Time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        Time.SetLocalTimeZone(TimeZoneInfo.Utc);
        Tracker = new TrackerService(Store, Time);
        Tracker.EnsureLoadedAsync().GetAwaiter().GetResult();

        Services.AddSingleton<ITrackerStore>(Store);
        Services.AddSingleton(Tracker);
        Services.AddSingleton<ToastService>();
        Services.AddSingleton(Themes);
        Services.AddSingleton<TimeProvider>(Time);
        Services.AddSingleton<ReminderService>();
        Services.AddSingleton(PlatformInfo.Browser);
        Services.AddSingleton<IKeyValueStorage, BrowserKeyValueStorage>();
        Services.AddSingleton<IFileExporter, BrowserFileExporter>();
        Services.AddSingleton<INotificationPlatform, BrowserNotificationPlatform>();
        Services.AddSingleton<IReminderScheduler, NoReminderScheduler>();
        Services.AddSingleton<IAppUpdater>(Updater);
        Services.AddSingleton<IAppIconSwitcher>(AppIcon);
        Services.AddSingleton<ISplashLook>(Splash);
        Services.AddSingleton<IStepCounter>(StepCounter);
        Services.AddSingleton(new StepSync(Tracker, StepCounter, StepStorage));
        Services.AddSingleton<IReleaseSource>(Releases);
        Services.AddSingleton<UpdateService>();
        Services.AddSingleton<IBackupFolder>(BackupFolder);
        Services.AddSingleton<IBackupScheduler>(BackupScheduler);
        Services.AddSingleton<BackupService>();
        Services.AddSingleton<RestorePointStore>();
        Services.AddSingleton<RestorePointService>();
        Services.AddSingleton<ISyncRelay>(SyncRelay); // sync (#214)
        Services.AddSingleton<ISyncCipher, FakeSyncCipher>();
        Services.AddSingleton(sp => new SyncService(Tracker, sp.GetRequiredService<RestorePointService>(), SyncRelay,
            sp.GetRequiredService<ISyncCipher>(), SyncStorage, Time));
        Diagnostics = new DiagnosticLog(LogStorage, Time);
        Services.AddSingleton<IDiagnosticLog>(Diagnostics);
        Services.AddSingleton<IDeviceDetails>(Device);
        Services.AddSingleton<IAppWindow>(AppWindow);
        Services.AddSingleton(Links); // pages asked from outside, e.g. the widget (#341)
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    protected InMemoryTrackerStore Store { get; }

    /// <summary>Pages asked from outside the app (#341).</summary>
    protected AppLinks Links { get; } = new();

    /// <summary>The sync relay's mailboxes (#214).</summary>
    protected FakeSyncRelay SyncRelay { get; } = new();

    /// <summary>Where the sync link is kept.</summary>
    protected MemoryKeyValueStorage SyncStorage { get; } = new();

    /// <summary>Not supported by default, like the web app; tests of in-app updates turn it on.</summary>
    protected FakeAppUpdater Updater { get; } = new();

    protected FakeReleaseSource Releases { get; } = new();

    /// <summary>The launcher icon (#165): off by default, like the web app.</summary>
    protected FakeAppIconSwitcher AppIcon { get; } = new();

    protected FakeSplashLook Splash { get; } = new();

    /// <summary>The phone's step counter (#193): none by default, like the web app.</summary>
    protected FakeStepCounter StepCounter { get; } = new();

    /// <summary>Where the last step reading is kept.</summary>
    protected MemoryKeyValueStorage StepStorage { get; } = new();

    /// <summary>Not supported by default, like the web app; tests of Android backups turn it on.</summary>
    protected FakeBackupFolder BackupFolder { get; } = new();

    protected FakeBackupScheduler BackupScheduler { get; } = new();

    protected FakeTimeProvider Time { get; }

    /// <summary>The diagnostic log (#88), in its own storage so tests can read what was written.</summary>
    protected DiagnosticLog Diagnostics { get; }

    protected MemoryKeyValueStorage LogStorage { get; } = new();

    protected FakeDeviceDetails Device { get; } = new();

    /// <summary>The window: none, like the browser's, unless a test makes it the Windows app's (#302).</summary>
    protected FakeAppWindow AppWindow { get; } = new();

    protected TrackerService Tracker { get; }

    /// <summary>A theme for the tests (#150): a starry tile, a moon at the top right, cards drawn as 9-slices, a shooting star (#203).</summary>
    protected static readonly Theme TestTheme = new("test-night", "Test night", "starry-night",
        [
            new(new("stars.png", 32, 32), Repeat: ThemeRepeat.Both),
            new(new("moon.png", 24, 24), ThemeAnchor.TopRight, 12, 20),
        ],
        Card: new(new("card.png", 24, 24), 6),
        ShootingStars: [new(new("shoot.png", 16, 16), new("shoot-b.png", 16, 16))]);

    protected ThemeCatalog Themes { get; } = new([TestTheme]);

    protected Activity Add(Activity activity)
    {
        Tracker.SaveActivityAsync(activity).GetAwaiter().GetResult();
        return activity;
    }

    /// <summary>Runs tracker operations synchronously: the in-memory store completes them immediately.</summary>
    protected static void Sync(Task task) => task.GetAwaiter().GetResult();

    protected static T Sync<T>(Task<T> task) => task.GetAwaiter().GetResult();

    /// <summary>A to-do list's page (#129): Today, Backlog or a list you made.</summary>
    protected IRenderedComponent<ActivityTracker.UI.Pages.TodoListPage> RenderList(Guid listId) =>
        Render<ActivityTracker.UI.Pages.TodoListPage>(p => p.Add(x => x.Key, ActivityTracker.UI.Pages.TodoListPage.KeyOf(listId)));

    /// <summary>The Today tab: tracker row, to-do card, activities card and pinned lists (#143).</summary>
    protected IRenderedComponent<ActivityTracker.UI.Pages.Home> RenderToday() => Render<ActivityTracker.UI.Pages.Home>();

    protected IRenderedComponent<ActivityTracker.UI.Pages.TodoListPage> RenderBacklog() => RenderList(TodoList.BacklogId);

    protected Activity AddTemplate(string key) => Add(ActivityTemplates.Create(key, Today.AddDays(-30)));

    protected static Activity Check(string name, Frequency frequency = Frequency.None) => new()
    {
        Name = name,
        Icon = "✅",
        Color = "#22c55e",
        StartDate = Today.AddDays(-30),
        Schedule = new Schedule { Frequency = frequency },
    };
}
