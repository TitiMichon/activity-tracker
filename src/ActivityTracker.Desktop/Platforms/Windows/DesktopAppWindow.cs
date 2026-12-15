using ActivityTracker.UI.Platform;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace ActivityTracker.Desktop;

/// <summary>
/// The Windows app's window (#302): small and a bit see-through in the bottom-right corner over the other windows, or
/// the whole app in a normal window. Its icon next to the clock shows or hides it (#306).
/// </summary>
public sealed class DesktopAppWindow : IAppWindow
{
    /// <summary>The small window, in device-independent pixels.</summary>
    public const int CompactWidth = 340, CompactHeight = 480;

    public const int FullWidth = 1000, FullHeight = 780;

    /// <summary>Space left between the small window and the screen's edges (and the taskbar).</summary>
    private const int Margin = 16;

    private Microsoft.Maui.Controls.Window? _window;
    private TrayIcon? _tray;
    private bool _compact, _quitting;

    public bool CanCompact => true;

    public event Action<bool>? Changed;

    /// <summary>Keeps the MAUI window, made compact once it's shown, with its icon next to the clock (#306).</summary>
    public void Attach(Microsoft.Maui.Controls.Window window)
    {
        _window = window;
        // Started in the background (after an update) it may never be activated: set up as soon as it exists (#323).
        window.Created += (_, _) => Setup();
        window.Activated += (_, _) =>
        {
            Setup();
            KeepOnTop();
        };
    }

    private bool _layoutWatched;

    /// <summary>MAUI gives its title row its room back now and then (a black band on top, #317): taken again.</summary>
    private void WatchLayout(Microsoft.UI.Xaml.Window native)
    {
        if (_layoutWatched || native.Content is not Microsoft.UI.Xaml.FrameworkElement root)
        {
            return;
        }

        _layoutWatched = true;
        root.LayoutUpdated += (_, _) =>
        {
            if (_compact && (_page is null || _page.Margin.Top > 0 || _row?.Visibility == Microsoft.UI.Xaml.Visibility.Visible))
            {
                ShowTitleRow(native, false);
            }
        };
    }

    private void Setup()
    {
        if (_tray is not null || Native() is not { } native)
        {
            return;
        }

        _hitTest = OnHitTest;
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(native);
        SetWindowSubclass(_handle, _hitTest, 2, IntPtr.Zero);
        _tray = new TrayIcon(WinRT.Interop.WindowNative.GetWindowHandle(native), "Activity Tracker", Toggle,
            ("Open the app", () => Expand()), ("Quit", Quit));
        WatchLayout(native);
        native.AppWindow.Closing += (_, e) =>
        {
            // Closing the whole app goes back to the small window; the small one hides. Quit is in the icon's menu.
            if (!_quitting)
            {
                e.Cancel = true;
                if (_compact)
                {
                    native.AppWindow.Hide();
                }
                else
                {
                    Compact();
                }
            }
        };
        Compact();
    }

    /// <summary>Once the page is there: MAUI's title row exists only then, and the small window has none.</summary>
    public void PageShown()
    {
        Setup();
        KeepOnTop();
        if (_compact && Native() is { } window)
        {
            WatchLayout(window);
            ShowTitleRow(window, false);
        }
    }

    /// <summary>Set up before Windows showed it, the small window loses its place over the others: given back.</summary>
    private void KeepOnTop()
    {
        if (_compact && Native() is { } window)
        {
            OnTop(window, true);
        }
    }

    private PointInt32 _moveFrom;
    private Point _mouseFrom;

    /// <summary>
    /// A move from the page starts (#313, #317): the window follows the mouse as Windows sees it (#325: the page's own
    /// coordinates shook while the window moved), no system move loop.
    /// </summary>
    public void MoveStart() => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (Native() is { } window && GetCursorPos(out _mouseFrom))
        {
            _moveFrom = window.AppWindow.Position;
        }
    });

    public void Moving() => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (_compact && Native() is { } window && GetCursorPos(out var mouse))
        {
            window.AppWindow.Move(new PointInt32(_moveFrom.X + mouse.X - _mouseFrom.X, _moveFrom.Y + mouse.Y - _mouseFrom.Y));
        }
    });

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    /// <summary>It stays there, the next times too.</summary>
    public void MoveEnd() => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (_compact && Native() is { } window)
        {
            Placed = (window.AppWindow.Position.X, window.AppWindow.Position.Y);
        }
    });

    private const string PlacedKey = "small-window-position";

    /// <summary>Where the small window was put, kept for the next starts; null: the bottom-right corner.</summary>
    private static (int X, int Y)? Placed
    {
        get
        {
            try
            {
                return Preferences.Default.Get(PlacedKey, "") is { Length: > 0 } text && text.Split(',') is [var x, var y]
                    && int.TryParse(x, out var left) && int.TryParse(y, out var top) ? (left, top) : null;
            }
            catch (Exception)
            {
                return null; // best effort
            }
        }
        set
        {
            try
            {
                Preferences.Default.Set(PlacedKey, value is { } at ? $"{at.X},{at.Y}" : "");
            }
            catch (Exception)
            {
                // best effort
            }
        }
    }

    public Task CompactAsync()
    {
        Compact();
        return Task.CompletedTask;
    }

    public Task ExpandAsync()
    {
        Expand();
        return Task.CompletedTask;
    }

    public Task HideAsync()
    {
        Native()?.AppWindow.Hide();
        return Task.CompletedTask;
    }

    /// <summary>The icon's click: hides the window, or shows it again as it was.</summary>
    private void Toggle()
    {
        if (Native() is not { } window)
        {
            return;
        }

        if (window.AppWindow.IsVisible)
        {
            window.AppWindow.Hide();
        }
        else if (_compact)
        {
            Compact();
        }
        else
        {
            Expand();
        }
    }

    public bool StartsWithWindows => WindowsShortcuts.StartsWithWindows;

    public Task SetStartsWithWindowsAsync(bool on)
    {
        WindowsShortcuts.SetStartsWithWindows(on);
        return Task.CompletedTask;
    }

    public Task<bool> AddDesktopShortcutAsync() => WindowsShortcuts.AddDesktopShortcutAsync();

    public Task<bool> AddStartMenuShortcutAsync() => WindowsShortcuts.AddStartMenuShortcutAsync();

    /// <summary>Closes the app for good (the icon's menu, or an update).</summary>
    public void Quit()
    {
        _quitting = true;
        _tray?.Dispose();
        _tray = null;
        Microsoft.Maui.Controls.Application.Current?.Quit();
    }

    private void Expand()
    {
        if (Native() is not { } window)
        {
            return;
        }

        _compact = false;
        var area = WorkArea(window);
        var (width, height) = (Scaled(window, FullWidth), Scaled(window, FullHeight));
        if (window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(true, true);
            presenter.IsMaximizable = true;
            presenter.IsResizable = true;
            presenter.IsAlwaysOnTop = false;
        }

        ShowTitleRow(window, true);

        window.AppWindow.IsShownInSwitchers = true;
        window.AppWindow.MoveAndResize(new RectInt32(
            area.X + Math.Max(0, (area.Width - width) / 2), area.Y + Math.Max(0, (area.Height - height) / 2),
            Math.Min(width, area.Width), Math.Min(height, area.Height)));
        OnTop(window, false);
        SeeThrough(window, 255);
        window.AppWindow.Show();
        window.Activate();
        Changed?.Invoke(false);
    }

    /// <summary>Small in the bottom-right corner, over the other windows: no title bar, not in the taskbar.</summary>
    private void Compact()
    {
        if (Native() is not { } window)
        {
            return;
        }

        _compact = true;
        var area = WorkArea(window);
        var (width, height, margin) = (Scaled(window, CompactWidth), Scaled(window, CompactHeight), Scaled(window, Margin));
        if (window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(true, false);
            presenter.IsMaximizable = false; // a double click there never makes it full screen (#311)
            presenter.IsResizable = false; // a fixed size: no resize arrows over its bar (#319)
            presenter.IsAlwaysOnTop = true;
        }

        ShowTitleRow(window, false);

        window.AppWindow.IsShownInSwitchers = false;
        // Where it was put (#313), or the bottom-right corner; on the screen still.
        var (x, y) = Placed is { } at ? (at.X, at.Y) : (area.X + area.Width - width - margin, area.Y + area.Height - height - margin);
        x = Math.Clamp(x, area.X, Math.Max(area.X, area.X + area.Width - width));
        y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Y + area.Height - height));
        window.AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
        window.AppWindow.Show();
        OnTop(window, true);
        SeeThrough(window, CompactOpacity);
        Changed?.Invoke(true);
    }

    /// <summary>
    /// MAUI draws its own row with the title under Windows' title bar, and keeps the page under it: both go with the
    /// title bar.
    /// </summary>
    private void ShowTitleRow(Microsoft.UI.Xaml.Window window, bool shown)
    {
        // Windows keeps a see-through strip over the title row that takes the clicks (drag, double click for full
        // screen, #311): it goes with the row.
        var height = shown ? TitleBarHeightOption.Standard : TitleBarHeightOption.Collapsed;
        if (window.AppWindow.TitleBar.PreferredHeightOption != height)
        {
            window.AppWindow.TitleBar.PreferredHeightOption = height;
        }

        if (Strip(WinRT.Interop.WindowNative.GetWindowHandle(window)) is var strip && strip != IntPtr.Zero && strip != _strip)
        {
            _strip = strip;
            SetWindowSubclass(strip, _hitTest!, 3, IntPtr.Zero);
        }

        if ((_row ??= Find(window.Content, "AppTitleBarContainer")) is { } row)
        {
            row.Visibility = shown ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
        }

        if (Find(window.Content, "ContentGrid") is { } page)
        {
            if (_page != page)
            {
                // MAUI puts the room back when it lays the window out again: taken away again while small.
                _page = page;
                _pageMargin = page.Margin;
                page.RegisterPropertyChangedCallback(Microsoft.UI.Xaml.FrameworkElement.MarginProperty, (_, _) =>
                {
                    if (_compact && page.Margin.Top > 0)
                    {
                        _pageMargin = page.Margin;
                        page.Margin = new Microsoft.UI.Xaml.Thickness(0);
                    }
                });
            }

            page.Margin = shown ? _pageMargin ?? page.Margin : new Microsoft.UI.Xaml.Thickness(0);
        }

        ClipStrip(!shown);
    }

    /// <summary>The page, and its room for the title row, given back with the title bar.</summary>
    private Microsoft.UI.Xaml.FrameworkElement? _page, _row;
    private Microsoft.UI.Xaml.Thickness? _pageMargin;

    private static Microsoft.UI.Xaml.FrameworkElement? Find(Microsoft.UI.Xaml.DependencyObject? element, string name)
    {
        if (element is null)
        {
            return null;
        }

        if (element is Microsoft.UI.Xaml.FrameworkElement { Name: var found } framework && found == name)
        {
            return framework;
        }

        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(element); i++)
        {
            if (Find(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(element, i), name) is { } inside)
            {
                return inside;
            }
        }

        return null;
    }

    /// <summary>Windows' see-through window over the title row, which takes its clicks.</summary>
    private static IntPtr Strip(IntPtr window)
    {
        var found = IntPtr.Zero;
        EnumChildWindows(window, (child, _) =>
        {
            var name = new System.Text.StringBuilder(64);
            GetClassName(child, name, name.Capacity);
            if (name.ToString() == "InputNonClientPointerSource")
            {
                found = child;
                return false;
            }

            return true;
        }, IntPtr.Zero);
        return found;
    }

    private delegate bool EnumProc(IntPtr window, IntPtr data);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int size);

    private IntPtr _strip, _handle;
    private const uint ExitSizeMove = 0x0232;

    /// <summary>The bar's free part, from the page (#351): from its left to its right, in the page's pixels.</summary>
    private double _dragLeft, _dragRight;

    public void SetDragArea(double left, double right) => MainThread.BeginInvokeOnMainThread(() =>
    {
        (_dragLeft, _dragRight) = (left, right);
        ClipStrip(_compact);
    });

    /// <summary>
    /// Small, the strip is cut down to the bar's free part (#353): elsewhere the clicks reach the page itself (letting
    /// them through the strip lost them: the page is in another process). The whole window gets it back.
    /// </summary>
    private void ClipStrip(bool small)
    {
        if (_strip == IntPtr.Zero)
        {
            return;
        }

        if (!small)
        {
            SetWindowRgn(_strip, IntPtr.Zero, true);
            return;
        }

        var scale = GetDpiForWindow(_handle) / 96.0;
        var region = _dragRight > _dragLeft
            ? CreateRectRgn((int)Math.Round(_dragLeft * scale), 0, (int)Math.Round(_dragRight * scale), 1000)
            : CreateRectRgn(0, 0, 0, 0);
        SetWindowRgn(_strip, region, true); // Windows owns the region from now
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    private const uint SetCursorMessage = 0x0020;
    private static readonly IntPtr MoveCursor = LoadCursor(IntPtr.Zero, new IntPtr(32646)); // the ✥ arrows, as the bar's

    [DllImport("user32.dll")]
    private static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr cursor);

    private const uint HitTest = 0x0084;
    private static readonly IntPtr Caption = new(2), Client = new(1);
    private SubclassProc? _hitTest; // kept: Windows calls it as long as the window lives

    /// <summary>
    /// The small window has no title bar, but Windows still takes its top for one (MAUI's title row, hidden): the list
    /// buttons there got dragged, and a double click made it full screen (#311). Small, it's all page.
    /// </summary>
    private IntPtr OnHitTest(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data)
    {
        if (message == HitTest && _compact && window == _strip)
        {
            return Caption; // cut down to the bar's free part (#353): it moves the window, up to its top edge (#351)
        }

        if (message == SetCursorMessage && _compact && window == _strip)
        {
            SetCursor(MoveCursor);
            return new IntPtr(1);
        }

        if (message == ExitSizeMove && _compact && window == _handle)
        {
            MoveEnd(); // moved from the strip, by Windows: it stays there too
        }

        var hit = DefSubclassProc(window, message, wParam, lParam);
        return message == HitTest && _compact && hit == Caption ? Client : hit;
    }

    private delegate IntPtr SubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr window, SubclassProc proc, nuint id, IntPtr data);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    private static readonly IntPtr Topmost = new(-1), NotTopmost = new(-2);

    /// <summary>How much the small window covers what's behind it (0-255). A blurred backdrop can't show through the web view.</summary>
    private const byte CompactOpacity = 215;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr window, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);

    /// <summary>The whole window a bit see-through, or solid again.</summary>
    private static void SeeThrough(Microsoft.UI.Xaml.Window window, byte alpha)
    {
        const int ExStyle = -20, Layered = 0x80000;
        const uint ByAlpha = 0x2;
        var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        SetWindowLong(handle, ExStyle, GetWindowLong(handle, ExStyle) | Layered);
        SetLayeredWindowAttributes(handle, 0, alpha, ByAlpha);
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    /// <summary>Over the other windows or not, for Windows itself too (the presenter's flag alone may not stick).</summary>
    private static void OnTop(Microsoft.UI.Xaml.Window window, bool onTop) =>
        SetWindowPos(WinRT.Interop.WindowNative.GetWindowHandle(window), onTop ? Topmost : NotTopmost, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);

    private Microsoft.UI.Xaml.Window? Native() => _window?.Handler?.PlatformView as Microsoft.UI.Xaml.Window;

    /// <summary>The screen the window is on, without the taskbar.</summary>
    private static RectInt32 WorkArea(Microsoft.UI.Xaml.Window window) =>
        DisplayArea.GetFromWindowId(window.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;

    /// <summary>Device-independent pixels to the screen's pixels (125%, 150%… scaling).</summary>
    private static int Scaled(Microsoft.UI.Xaml.Window window, int pixels) =>
        (int)Math.Round(pixels * (window.Content?.XamlRoot?.RasterizationScale ?? 1));
}
