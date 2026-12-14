using ActivityTracker.UI.Platform;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Mobile;

// Launched through the icon aliases of the manifest (#165), one per app icon: a fixed name, which they point to.
[Activity(Name = "com.titimichon.activitytracker.MainActivity", Exported = true, Theme = "@style/Maui.SplashTheme", LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    /// <summary>A page to open (#341), e.g. "todo/today" from the to-do widget.</summary>
    public const string RouteExtra = "route";

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        OpenRoute(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenRoute(intent);
    }

    private static void OpenRoute(Intent? intent)
    {
        if (intent?.GetStringExtra(RouteExtra) is { Length: > 0 } route)
        {
            intent.RemoveExtra(RouteExtra);
            IPlatformApplication.Current?.Services.GetService<AppLinks>()?.Open(route);
        }
    }
}
