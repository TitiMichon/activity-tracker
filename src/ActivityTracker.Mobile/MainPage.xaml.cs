namespace ActivityTracker.Mobile;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
#if ANDROID
        // The sync QR scanner (#214) needs the camera in the web view.
        blazorWebView.BlazorWebViewInitialized += (_, e) =>
            e.WebView.SetWebChromeClient(new CameraChromeClient(e.WebView.WebChromeClient!));
#endif
    }
}
