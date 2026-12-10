namespace ActivityTracker.Desktop;

public partial class MainPage : ContentPage
{
    public MainPage(DesktopAppWindow window)
    {
        InitializeComponent();
        blazorWebView.BlazorWebViewInitialized += (_, _) => window.PageShown();
    }
}
