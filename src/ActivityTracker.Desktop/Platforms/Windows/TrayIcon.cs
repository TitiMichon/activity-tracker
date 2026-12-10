using System.Runtime.InteropServices;

namespace ActivityTracker.Desktop;

/// <summary>
/// The app's icon in the notification area, next to the clock (#306): a click shows or hides the small window, a
/// right-click opens a menu. It listens to the window's own messages.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8000 + 1; // WM_APP + 1
    private const int LeftUp = 0x0202, RightUp = 0x0205;
    private const uint Add = 0, Delete = 2, WithMessage = 1, WithIcon = 2, WithTip = 4;

    private readonly IntPtr _window;
    private readonly Action _click;
    private readonly (string Text, Action Run)[] _menu;
    private readonly SubclassProc _proc; // kept: Windows calls it as long as the icon lives
    private bool _shown;

    public TrayIcon(IntPtr window, string tip, Action click, params (string Text, Action Run)[] menu)
    {
        (_window, _click, _menu) = (window, click, menu);
        _proc = OnMessage;
        SetWindowSubclass(window, _proc, 1, IntPtr.Zero);

        var data = Data();
        data.uFlags = WithMessage | WithIcon | WithTip;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = AppIcon();
        data.szTip = tip;
        _shown = Shell_NotifyIcon(Add, ref data);
    }

    private NotifyIconData Data() => new() { cbSize = Marshal.SizeOf<NotifyIconData>(), hWnd = _window, uID = 1 };

    /// <summary>The exe's own icon (the app's), or Windows' plain app icon.</summary>
    private static IntPtr AppIcon()
    {
        var icon = Environment.ProcessPath is { } exe ? ExtractIcon(IntPtr.Zero, exe, 0) : IntPtr.Zero;
        return icon > 1 ? icon : LoadIcon(IntPtr.Zero, new IntPtr(32512));
    }

    private IntPtr OnMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data)
    {
        if (message == CallbackMessage)
        {
            switch ((int)lParam & 0xFFFF)
            {
                case LeftUp:
                    _click();
                    break;
                case RightUp:
                    ShowMenu();
                    break;
            }

            return IntPtr.Zero;
        }

        return DefSubclassProc(window, message, wParam, lParam);
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        for (var i = 0; i < _menu.Length; i++)
        {
            AppendMenu(menu, 0, (uint)(i + 1), _menu[i].Text);
        }

        GetCursorPos(out var at);
        SetForegroundWindow(_window); // or the menu doesn't close when clicking elsewhere
        var chosen = TrackPopupMenuEx(menu, 0x0100 /* return the choice */ | 0x0020 /* bottom-aligned */, at.X, at.Y, _window, IntPtr.Zero);
        DestroyMenu(menu);
        if (chosen > 0 && chosen <= _menu.Length)
        {
            _menu[chosen - 1].Run();
        }
    }

    public void Dispose()
    {
        if (_shown)
        {
            var data = Data();
            Shell_NotifyIcon(Delete, ref data);
            _shown = false;
        }

        RemoveWindowSubclass(_window, _proc, 1);
    }

    private delegate IntPtr SubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public uint uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint message, ref NotifyIconData data);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractIcon(IntPtr instance, string file, int index);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr instance, IntPtr name);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr window, SubclassProc proc, nuint id, IntPtr data);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(IntPtr window, SubclassProc proc, nuint id);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, uint id, string text);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr window, IntPtr options);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);
}
