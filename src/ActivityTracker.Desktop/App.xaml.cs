namespace ActivityTracker.Desktop;

public partial class App : Application
{
    private readonly DesktopAppWindow _window;

    public App(DesktopAppWindow window)
    {
        InitializeComponent();
        _window = window;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new MainPage(_window)) { Title = "Activity Tracker" };
        _window.Attach(window);
        return window;
    }
}
