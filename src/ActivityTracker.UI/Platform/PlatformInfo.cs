namespace ActivityTracker.UI.Platform;

/// <summary>Describes the host so screens can word platform-specific help correctly.</summary>
/// <param name="IsNative">True in an installed native app (Android, Windows), false in the browser.</param>
/// <param name="IsDesktop">True in the Windows app (#302).</param>
public sealed record PlatformInfo(bool IsNative, bool IsDesktop = false)
{
    public static PlatformInfo Browser { get; } = new(false);

    public static PlatformInfo Android { get; } = new(true);

    public static PlatformInfo Windows { get; } = new(true, true);

    public string HowToUnblockNotifications =>
        IsDesktop ? "Allow them in Windows Settings → System → Notifications"
        : IsNative ? "Allow them in Android Settings → Apps → Activity Tracker → Notifications"
        : "Allow them in your browser's site settings";
}
