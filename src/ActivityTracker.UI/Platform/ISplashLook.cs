namespace ActivityTracker.UI.Platform;

/// <summary>
/// The splash screen in the colors of the look in use (#178). Android draws its splash before the app runs, so the app
/// tells it which one to use the next time. Only the Android app has one.
/// </summary>
public interface ISplashLook
{
    /// <summary>The next splash takes this color preset's background (a <c>ColorPreset.Id</c>); null for the app's own.</summary>
    void Use(string? lookId);
}

public sealed class NoSplashLook : ISplashLook
{
    public void Use(string? lookId)
    {
    }
}
