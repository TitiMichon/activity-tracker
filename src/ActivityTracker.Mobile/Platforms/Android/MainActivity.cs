using Android.App;
using Android.Content.PM;

namespace ActivityTracker.Mobile;

// Launched through the icon aliases of the manifest (#165), one per app icon: a fixed name, which they point to.
[Activity(Name = "com.titimichon.activitytracker.MainActivity", Exported = true, Theme = "@style/Maui.SplashTheme", LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
}
