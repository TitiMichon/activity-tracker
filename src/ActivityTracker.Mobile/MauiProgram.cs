using ActivityTracker.Mobile.Platform;
using ActivityTracker.UI;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;

namespace ActivityTracker.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        AppCulture.UseEnglish(); // English dates until the translations (#142, #113)
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddActivityTracker();

        // Data lives in the app's private folder (not in the WebView): kept with the app and readable from native code.
        builder.Services.AddSingleton(PlatformInfo.Android);
        builder.Services.AddSingleton<IKeyValueStorage>(new FileKeyValueStorage(FileSystem.AppDataDirectory));
        builder.Services.AddSingleton<IFileExporter, ShareFileExporter>();
        builder.Services.AddSingleton<IDeviceDetails, AndroidDeviceDetails>();
        builder.Services.AddSingleton<INotificationPlatform, NativeNotificationPlatform>();
        builder.Services.AddSingleton<IReminderScheduler, AndroidReminderScheduler>();
        builder.Services.AddSingleton<IAppUpdater, AndroidAppUpdater>();
        builder.Services.AddSingleton<IAppIconSwitcher, AndroidAppIconSwitcher>(); // #165
        builder.Services.AddSingleton<ISplashLook, AndroidSplashLook>(); // #178
        builder.Services.AddSingleton<IStepCounter, AndroidStepCounter>(); // Steps tracker (#193)
        builder.Services.AddSingleton<IBackupFolder, AndroidBackupFolder>(_ => new AndroidBackupFolder());
        builder.Services.AddSingleton<IBackupScheduler, AndroidBackupScheduler>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif

        var app = builder.Build();
        DiagnosticHooks.Install(app.Services.GetRequiredService<IDiagnosticLog>()); // crashes go to Settings → Diagnostics (#88)
        // The to-do widget follows each change (#341).
        app.Services.GetRequiredService<Core.Services.TrackerService>().Changed += () => TodoWidget.Refresh(Android.App.Application.Context);
        return app;
    }
}
