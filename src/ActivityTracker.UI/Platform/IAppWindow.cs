namespace ActivityTracker.UI.Platform;

/// <summary>
/// The app's window on a desktop (#302): small in a corner over the other windows (the to-dos), or the whole app. Only
/// the Windows app has one; elsewhere it does nothing.
/// </summary>
public interface IAppWindow
{
    bool CanCompact { get; }

    /// <summary>Small, in the bottom-right corner, over the other windows.</summary>
    Task CompactAsync();

    /// <summary>The whole app, in a normal window.</summary>
    Task ExpandAsync();
}

/// <summary>No window to change: the browser and the phone.</summary>
public sealed class NoAppWindow : IAppWindow
{
    public bool CanCompact => false;

    public Task CompactAsync() => Task.CompletedTask;

    public Task ExpandAsync() => Task.CompletedTask;
}
