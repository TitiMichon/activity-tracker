namespace ActivityTracker.UI.Platform;

/// <summary>
/// A page asked from outside the app (#341), e.g. a to-do list from the phone's home screen widget: the layout opens it,
/// now or once it's there.
/// </summary>
public sealed class AppLinks
{
    private readonly object _gate = new();
    private string? _pending;
    private Action<string>? _opened;

    /// <summary>Opens <paramref name="route"/> (e.g. "todo/today"), as soon as the app's layout listens.</summary>
    public void Open(string route)
    {
        Action<string>? opened;
        lock (_gate)
        {
            opened = _opened;
            if (opened is null)
            {
                _pending = route;
                return;
            }
        }

        opened(route);
    }

    /// <summary>The layout listens; a page asked before it was there opens right away.</summary>
    public void Listen(Action<string> opened)
    {
        string? pending;
        lock (_gate)
        {
            _opened = opened;
            pending = _pending;
            _pending = null;
        }

        if (pending is not null)
        {
            opened(pending);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _opened = null;
        }
    }
}
