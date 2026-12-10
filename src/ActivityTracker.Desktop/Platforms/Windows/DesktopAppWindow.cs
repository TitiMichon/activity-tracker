using ActivityTracker.UI.Platform;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace ActivityTracker.Desktop;

/// <summary>
/// The Windows app's window (#302): small and a bit see-through in the bottom-right corner over the other windows, or
/// the whole app in a normal window.
/// </summary>
public sealed class DesktopAppWindow : IAppWindow
{
    /// <summary>The small window, in device-independent pixels.</summary>
    public const int CompactWidth = 340, CompactHeight = 480;

    public const int FullWidth = 1000, FullHeight = 780;

    /// <summary>Space left between the small window and the screen's edges (and the taskbar).</summary>
    private const int Margin = 16;

    private Microsoft.Maui.Controls.Window? _window;

    public bool CanCompact => true;

    /// <summary>Keeps the MAUI window, made compact once it's shown.</summary>
    public void Attach(Microsoft.Maui.Controls.Window window)
    {
        _window = window;
        var shown = false;
        window.Activated += (_, _) =>
        {
            if (!shown)
            {
                shown = true;
                Compact();
            }
        };
    }

    public Task CompactAsync()
    {
        Compact();
        return Task.CompletedTask;
    }

    public Task ExpandAsync()
    {
        if (Native() is { } window)
        {
            var area = WorkArea(window);
            var (width, height) = (Scaled(window, FullWidth), Scaled(window, FullHeight));
            window.AppWindow.MoveAndResize(new RectInt32(
                area.X + Math.Max(0, (area.Width - width) / 2), area.Y + Math.Max(0, (area.Height - height) / 2),
                Math.Min(width, area.Width), Math.Min(height, area.Height)));
            if (window.AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = false;
            }

            OnTop(window, false);
            SeeThrough(window, 255);
        }

        return Task.CompletedTask;
    }

    private void Compact()
    {
        if (Native() is not { } window)
        {
            return;
        }

        var area = WorkArea(window);
        var (width, height, margin) = (Scaled(window, CompactWidth), Scaled(window, CompactHeight), Scaled(window, Margin));
        window.AppWindow.MoveAndResize(new RectInt32(area.X + area.Width - width - margin, area.Y + area.Height - height - margin, width, height));
        if (window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
        }

        OnTop(window, true);
        SeeThrough(window, CompactOpacity);
    }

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
