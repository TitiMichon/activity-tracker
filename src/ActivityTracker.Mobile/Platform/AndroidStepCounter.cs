using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;
using Android.Content;
using Android.Hardware;
using Android.OS;

namespace ActivityTracker.Mobile.Platform;

/// <summary>
/// The phone's step counter (#193): Android's TYPE_STEP_COUNTER sensor, the steps since the phone started. Reading it
/// briefly listens to the sensor, which sends its value as soon as it listens. From Android 10, the user allows it first
/// ("Physical activity", ACTIVITY_RECOGNITION).
/// </summary>
public sealed class AndroidStepCounter : IStepCounter
{
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    private static Context Context => global::Android.App.Application.Context;

    private static SensorManager? Sensors => Context.GetSystemService(Context.SensorService) as SensorManager;

    public bool IsSupported => Sensors?.GetDefaultSensor(SensorType.StepCounter) is not null;

    public bool HasAccess => !OperatingSystem.IsAndroidVersionAtLeast(29)
        || Context.CheckSelfPermission(global::Android.Manifest.Permission.ActivityRecognition) == global::Android.Content.PM.Permission.Granted;

    public async Task<bool> RequestAccessAsync()
    {
        if (HasAccess)
        {
            return true;
        }

        var status = await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<ActivityRecognitionPermission>);
        return status == PermissionStatus.Granted;
    }

    public async Task<StepReading?> ReadAsync()
    {
        if (Sensors is not { } sensors || sensors.GetDefaultSensor(SensorType.StepCounter) is not { } sensor || !HasAccess)
        {
            return null;
        }

        var listener = new OneReading();
        if (!sensors.RegisterListener(listener, sensor, SensorDelay.Normal))
        {
            return null;
        }

        try
        {
            var done = await Task.WhenAny(listener.Value.Task, Task.Delay(ReadTimeout));
            if (done != listener.Value.Task)
            {
                return null;
            }

            var bootedAt = DateTimeOffset.Now - TimeSpan.FromMilliseconds(SystemClock.ElapsedRealtime());
            return new StepReading(await listener.Value.Task, bootedAt);
        }
        finally
        {
            sensors.UnregisterListener(listener);
        }
    }

    /// <summary>Takes the first value the sensor sends.</summary>
    private sealed class OneReading : Java.Lang.Object, ISensorEventListener
    {
        public TaskCompletionSource<double> Value { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnAccuracyChanged(Sensor? sensor, SensorStatus accuracy)
        {
        }

        public void OnSensorChanged(SensorEvent? e)
        {
            if (e?.Values is { Count: > 0 } values)
            {
                Value.TrySetResult(values[0]);
            }
        }
    }

    /// <summary>"Physical activity" (Android 10+), which MAUI has no permission class for.</summary>
    private sealed class ActivityRecognitionPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            OperatingSystem.IsAndroidVersionAtLeast(29) ? [(global::Android.Manifest.Permission.ActivityRecognition, true)] : [];
    }
}
