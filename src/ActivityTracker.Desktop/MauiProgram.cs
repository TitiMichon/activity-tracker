using ActivityTracker.UI;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;

namespace ActivityTracker.Desktop;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        AppCulture.UseEnglish(); // English dates until the translations (#113)
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddActivityTracker();

        // Its own data in the user's app data folder; linked to the phone with Settings → Sync (#214).
        builder.Services.AddSingleton(PlatformInfo.Windows);
        builder.Services.AddSingleton<IKeyValueStorage>(new FileKeyValueStorage(FileSystem.AppDataDirectory));
        builder.Services.AddSingleton<DesktopAppWindow>();
        builder.Services.AddSingleton<IAppWindow>(sp => sp.GetRequiredService<DesktopAppWindow>());
        builder.Services.AddSingleton<IFileExporter, WindowsFileExporter>(); // #308: no JavaScript from outside the page
        builder.Services.AddSingleton<IDeviceDetails, WindowsDeviceDetails>();
        builder.Services.AddSingleton<INotificationPlatform, NoNotificationPlatform>();
        builder.Services.AddSingleton<IReminderScheduler, NoReminderScheduler>();
        builder.Services.AddSingleton<IAppUpdater, WindowsAppUpdater>(); // updates itself (#309)
        builder.Services.AddSingleton<IAppIconSwitcher, NoAppIconSwitcher>();
        builder.Services.AddSingleton<ISplashLook, NoSplashLook>();
        builder.Services.AddSingleton<IBackupFolder, WindowsBackupFolder>();
        builder.Services.AddSingleton<IBackupScheduler, NoBackupScheduler>();
        builder.Services.AddSingleton<IStepCounter, NoStepCounter>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif

        var app = builder.Build();
        DiagnosticHooks.Install(app.Services.GetRequiredService<IDiagnosticLog>()); // crashes go to Settings → Diagnostics (#88)
        return app;
    }
}
