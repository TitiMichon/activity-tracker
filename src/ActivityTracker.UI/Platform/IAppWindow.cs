namespace ActivityTracker.UI.Platform;

/// <summary>
/// The app's window on a desktop (#302): small in a corner over the other windows (the to-dos), or the whole app. Only
/// the Windows app has one; elsewhere it does nothing.
/// </summary>
public interface IAppWindow
{
    bool CanCompact { get; }

    /// <summary>
    /// The window became small (true) or the whole app (false), from the app or from outside it (the tray icon, closing
    /// the whole app): the layout shows the matching page.
    /// </summary>
    event Action<bool>? Changed;

    /// <summary>Small, in the bottom-right corner, over the other windows.</summary>
    Task CompactAsync();

    /// <summary>The whole app, in a normal window.</summary>
    Task ExpandAsync();

    /// <summary>Out of sight, until its icon next to the clock is clicked (#306).</summary>
    Task HideAsync();

    /// <summary>A move starts (#313): the window follows the mouse from now.</summary>
    void MoveStart();

    /// <summary>The mouse moved: the window follows it (#325).</summary>
    void Moving();

    /// <summary>The move is over: the window stays there, the next times too.</summary>
    void MoveEnd();

    /// <summary>
    /// Where the small window's bar is free, from <paramref name="left"/> to <paramref name="right"/> in the page's
    /// pixels (#351): Windows moves the window from there, up to its top edge.
    /// </summary>
    void SetDragArea(double left, double right)
    {
    }

    /// <summary>The app opens when Windows starts (#324).</summary>
    bool StartsWithWindows { get; }

    Task SetStartsWithWindowsAsync(bool on);

    /// <summary>Puts a shortcut to the app on the desktop (#324): false when Windows refused it.</summary>
    Task<bool> AddDesktopShortcutAsync();

    /// <summary>Puts the app in the Start menu (#335): false when Windows refused it.</summary>
    Task<bool> AddStartMenuShortcutAsync();
}

/// <summary>No window to change: the browser and the phone.</summary>
public sealed class NoAppWindow : IAppWindow
{
    public bool CanCompact => false;

    public event Action<bool>? Changed { add { } remove { } }

    public Task CompactAsync() => Task.CompletedTask;

    public Task ExpandAsync() => Task.CompletedTask;

    public Task HideAsync() => Task.CompletedTask;

    public void MoveStart()
    {
    }

    public void Moving()
    {
    }

    public void MoveEnd()
    {
    }

    public bool StartsWithWindows => false;

    public Task SetStartsWithWindowsAsync(bool on) => Task.CompletedTask;

    public Task<bool> AddDesktopShortcutAsync() => Task.FromResult(false);

    public Task<bool> AddStartMenuShortcutAsync() => Task.FromResult(false);
}
