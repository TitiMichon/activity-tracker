using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using ActivityTracker.UI.Sync;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace ActivityTracker.UI;

public static class ServiceCollectionExtensions
{
    /// <summary>App services shared by every host. The host also registers the platform services (see <see cref="AddBrowserPlatform"/>).</summary>
    public static IServiceCollection AddActivityTracker(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.TryAddSingleton<IAppWindow, NoAppWindow>(); // the Windows app brings its own (#302)
        services.AddSingleton<AppLinks>(); // pages opened from outside, e.g. a home screen widget (#341)
        services.AddSingleton<IDiagnosticLog, DiagnosticLog>(); // Settings → Diagnostics (#88)
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ILoggerProvider, DiagnosticLoggerProvider>());
        services.AddSingleton<KeyValueTrackerStore>();
        services.AddSingleton<RestorePointStore>();
        services.AddSingleton<ITrackerStore, HistoryTrackerStore>(); // daily restore points (#44)
        services.AddSingleton<RestorePointService>();
        services.AddSingleton<TrackerService>();
        services.AddSingleton<ToastService>();
        services.AddSingleton(ThemeCatalog.Default);
        services.AddSingleton<ReminderService>();
        services.AddSingleton<IReleaseSource>(sp =>
        {
            var log = sp.GetRequiredService<IDiagnosticLog>();
            var api = GitHubReleases.CreateClient();
            var feed = GitHubReleaseFeed.CreateClient();
            return new FallbackReleaseSource(
                new LoggedReleaseSource(new GitHubReleases(api), api.BaseAddress!.Host, log),
                new LoggedReleaseSource(new GitHubReleaseFeed(feed), feed.BaseAddress!.Host, log));
        });
        services.AddSingleton<UpdateService>();
        services.AddSingleton<BackupService>();
        services.AddSingleton<StepSync>(); // Steps trackers (#193)
        services.AddSingleton<ISyncRelay>(_ => new HttpSyncRelay(HttpSyncRelay.CreateClient())); // sync (#214)
        services.AddScoped<ISyncCipher, BrowserSyncCipher>(); // JS: scoped in the Android web view
        services.AddScoped<SyncService>();
        return services;
    }

    /// <summary>Platform services backed by browser APIs (web app).</summary>
    public static IServiceCollection AddBrowserPlatform(this IServiceCollection services)
    {
        services.AddSingleton(PlatformInfo.Browser);
        services.AddSingleton<IKeyValueStorage, BrowserKeyValueStorage>();
        services.AddSingleton<IFileExporter, BrowserFileExporter>();
        services.AddSingleton<IDeviceDetails, BrowserDeviceDetails>();
        services.AddSingleton<INotificationPlatform, BrowserNotificationPlatform>();
        services.AddSingleton<IReminderScheduler, NoReminderScheduler>();
        services.AddSingleton<IAppUpdater, NoAppUpdater>(); // the service worker updates the web app
        services.AddSingleton<IAppIconSwitcher, NoAppIconSwitcher>(); // a web app's icon is fixed
        services.AddSingleton<ISplashLook, NoSplashLook>(); // a web app's splash comes from its manifest
        services.AddSingleton<IBackupFolder, NoBackupFolder>(); // a browser cannot write files on its own: reminder + download
        services.AddSingleton<IBackupScheduler, NoBackupScheduler>();
        services.AddSingleton<IStepCounter, NoStepCounter>(); // no step counter in a browser
        return services;
    }
}
