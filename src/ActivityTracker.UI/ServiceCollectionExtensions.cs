using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.UI;

public static class ServiceCollectionExtensions
{
    /// <summary>App services shared by every host. The host also registers the platform services (see <see cref="AddBrowserPlatform"/>).</summary>
    public static IServiceCollection AddActivityTracker(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IDiagnosticLog, DiagnosticLog>(); // Settings → Diagnostics (#88)
        services.AddSingleton<KeyValueTrackerStore>();
        services.AddSingleton<RestorePointStore>();
        services.AddSingleton<ITrackerStore, HistoryTrackerStore>(); // daily restore points (#44)
        services.AddSingleton<RestorePointService>();
        services.AddSingleton<TrackerService>();
        services.AddSingleton<ToastService>();
        services.AddSingleton<ReminderService>();
        services.AddSingleton<IReleaseSource>(_ => new FallbackReleaseSource(
            new GitHubReleases(GitHubReleases.CreateClient()),
            new GitHubReleaseFeed(GitHubReleaseFeed.CreateClient())));
        services.AddSingleton<UpdateService>();
        services.AddSingleton<BackupService>();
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
        services.AddSingleton<IBackupFolder, NoBackupFolder>(); // a browser cannot write files on its own: reminder + download
        services.AddSingleton<IBackupScheduler, NoBackupScheduler>();
        return services;
    }
}
