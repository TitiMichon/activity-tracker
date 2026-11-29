using Android.App;
using Android.Content;
using Android.Content.PM;

namespace ActivityTracker.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private const int PickFolderRequest = 4301;

    private static TaskCompletionSource<Android.Net.Uri?>? _pickFolder;

    /// <summary>Opens the system folder picker (Storage Access Framework, backups #45); null when cancelled.</summary>
    public static Task<Android.Net.Uri?> PickFolderAsync() => MainThread.InvokeOnMainThreadAsync(() =>
    {
        var activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity
            ?? throw new InvalidOperationException("The app is not in the foreground.");
        _pickFolder?.TrySetResult(null);
        _pickFolder = new TaskCompletionSource<Android.Net.Uri?>();

        var intent = new Intent(Intent.ActionOpenDocumentTree);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission
            | ActivityFlags.GrantPersistableUriPermission | ActivityFlags.GrantPrefixUriPermission);
        activity.StartActivityForResult(intent, PickFolderRequest);
        return _pickFolder.Task;
    });

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode == PickFolderRequest)
        {
            _pickFolder?.TrySetResult(resultCode == Result.Ok ? data?.Data : null);
            _pickFolder = null;
        }
    }
}
