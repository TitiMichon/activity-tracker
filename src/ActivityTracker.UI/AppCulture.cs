using System.Globalization;

namespace ActivityTracker.UI;

/// <summary>
/// The app's text is English, so dates and numbers are too: without this, a phone in French formats "lun. 16 nov." inside
/// English sentences (#142). The translations (#113) will follow the phone's language instead.
/// </summary>
public static class AppCulture
{
    public static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    /// <summary>
    /// Call once at startup, before any page renders. The Android app only: the web app is built with invariant globalization,
    /// already English (and without the en-US data).
    /// </summary>
    public static void UseEnglish()
    {
        CultureInfo.DefaultThreadCurrentCulture = English;
        CultureInfo.DefaultThreadCurrentUICulture = English;
        CultureInfo.CurrentCulture = English;
        CultureInfo.CurrentUICulture = English;
    }
}
