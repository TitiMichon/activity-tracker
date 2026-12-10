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

    /// <summary>A move starts (#313): <see cref="MoveBy"/> counts from where the window is now.</summary>
    void MoveStart();

    /// <summary>The window, moved this far from where it was at <see cref="MoveStart"/>, in screen pixels.</summary>
    void MoveBy(int x, int y);

    /// <summary>The move is over: the window stays there, the next times too.</summary>
    void MoveEnd();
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

    public void MoveBy(int x, int y)
    {
    }

    public void MoveEnd()
    {
    }
}
