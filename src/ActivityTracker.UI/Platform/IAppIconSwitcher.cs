using ActivityTracker.Core.Services;

namespace ActivityTracker.UI.Platform;

/// <summary>
/// Changes the launcher icon's background (#165, see <see cref="AppIcons"/>). Only the Android app can: a web app's
/// icon is fixed by its manifest.
/// </summary>
public interface IAppIconSwitcher
{
    bool IsSupported { get; }

    /// <summary>The icon in use: an <see cref="AppIcon.Id"/>.</summary>
    string Current { get; }

    /// <summary>Uses that icon. The launcher can take a few seconds to show it.</summary>
    void Use(string id);
}

public sealed class NoAppIconSwitcher : IAppIconSwitcher
{
    public bool IsSupported => false;

    public string Current => AppIcons.DefaultId;

    public void Use(string id) => throw new NotSupportedException("The web app's icon can't change.");
}
