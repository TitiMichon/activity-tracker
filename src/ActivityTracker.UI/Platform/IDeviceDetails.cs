namespace ActivityTracker.UI.Platform;

/// <summary>What a sent diagnostic log says about the device (#88).</summary>
/// <param name="Platform">E.g. "Android 14 (API 34)", or "Web" and the browser's user agent.</param>
/// <param name="Device">Maker and model on Android; null in the browser.</param>
public sealed record DeviceDescription(string Platform, string? Device);

public interface IDeviceDetails
{
    Task<DeviceDescription> DescribeAsync();
}
