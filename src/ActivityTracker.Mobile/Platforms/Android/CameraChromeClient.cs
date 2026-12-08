using Android.Webkit;
using AWebView = Android.Webkit.WebView;

namespace ActivityTracker.Mobile;

/// <summary>
/// Lets the page open the camera, for the sync QR scanner (#214): asks Android for the camera, then grants the page's
/// request. Everything else goes to the Blazor web view's own client (file picker for restoring a backup, links).
/// </summary>
internal sealed class CameraChromeClient(WebChromeClient inner) : WebChromeClient
{
    public override void OnPermissionRequest(PermissionRequest? request)
    {
        if (request is null)
        {
            return;
        }

        if (request.GetResources()?.Contains(PermissionRequest.ResourceVideoCapture) != true)
        {
            inner.OnPermissionRequest(request);
            return;
        }

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            var status = await Permissions.RequestAsync<Permissions.Camera>();
            if (status == PermissionStatus.Granted)
            {
                request.Grant([PermissionRequest.ResourceVideoCapture]);
            }
            else
            {
                request.Deny();
            }
        });
    }

    public override bool OnShowFileChooser(AWebView? webView, IValueCallback? filePathCallback, FileChooserParams? fileChooserParams) =>
        inner.OnShowFileChooser(webView, filePathCallback, fileChooserParams);

    public override bool OnCreateWindow(AWebView? view, bool isDialog, bool isUserGesture, Android.OS.Message? resultMsg) =>
        inner.OnCreateWindow(view, isDialog, isUserGesture, resultMsg);

    public override void OnCloseWindow(AWebView? window) => inner.OnCloseWindow(window);

    public override bool OnConsoleMessage(ConsoleMessage? consoleMessage) => inner.OnConsoleMessage(consoleMessage);
}
