using ActivityTracker.UI.Platform;

namespace ActivityTracker.Mobile.Platform;

/// <summary>Android version and phone model, for the header of a sent diagnostic log (#88).</summary>
public sealed class AndroidDeviceDetails : IDeviceDetails
{
    public Task<DeviceDescription> DescribeAsync()
    {
        var device = DeviceInfo.Current;
        var api = (int)global::Android.OS.Build.VERSION.SdkInt;
        var platform = $"Android {device.VersionString} (API {api})";
        return Task.FromResult(new DeviceDescription(platform, $"{device.Manufacturer} {device.Model}".Trim()));
    }
}
