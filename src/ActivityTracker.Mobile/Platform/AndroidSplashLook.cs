using ActivityTracker.UI.Platform;

namespace ActivityTracker.Mobile.Platform;

/// <summary>
/// The splash in the look's colors (#178): one splash style per color preset (Resources/values/splash_looks.xml), which
/// Android 13+ uses from the next start. Older phones keep the indigo splash.
/// </summary>
public sealed class AndroidSplashLook : ISplashLook
{
    public void Use(string? lookId)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33) || Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is not { } activity)
        {
            return;
        }

        // 0 (no style) goes back to the manifest's splash: the app's indigo.
        var style = lookId is null ? 0 : activity.Resources!.GetIdentifier(StyleName(lookId), "style", activity.PackageName);
        activity.SplashScreen.SetSplashScreenTheme(style);
    }

    /// <summary>"splash_look_pastel_lavender" for the preset "pastel-lavender".</summary>
    public static string StyleName(string lookId) => "splash_look_" + lookId.Replace('-', '_');
}
