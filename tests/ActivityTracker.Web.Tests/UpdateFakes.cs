using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;

namespace ActivityTracker.Web.Tests;

public sealed class FakeAppUpdater : IAppUpdater
{
    public bool IsSupported { get; set; }

    public List<AppRelease> Installed { get; } = [];

    public int SettingsOpened { get; private set; }

    public Task<bool> OpenAppSettingsAsync()
    {
        SettingsOpened++;
        return Task.FromResult(true);
    }

    public Exception? Failure { get; set; }

    public Task InstallAsync(AppRelease release, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Installed.Add(release);
        return Task.CompletedTask;
    }
}

public sealed class FakeReleaseSource : IReleaseSource
{
    public List<AppRelease> Releases { get; } = [];

    public Exception? Failure { get; set; }

    public int Calls { get; private set; }

    public Task<IReadOnlyList<AppRelease>> GetReleasesAsync(CancellationToken cancellationToken = default)
    {
        Calls++;
        return Failure is not null ? Task.FromException<IReadOnlyList<AppRelease>>(Failure) : Task.FromResult<IReadOnlyList<AppRelease>>(Releases);
    }

    public AppRelease Add(string tag, bool prerelease = false, bool withApk = true)
    {
        var release = new AppRelease(SemVersion.Parse(tag), tag, prerelease, withApk ? $"https://example.test/{tag}.apk" : null);
        Releases.Add(release);
        return release;
    }
}

public sealed class MemoryKeyValueStorage : IKeyValueStorage
{
    private readonly Dictionary<string, string> _values = [];

    public Task<string?> GetAsync(string key) => Task.FromResult(_values.GetValueOrDefault(key));

    public Task SetAsync(string key, string value)
    {
        _values[key] = value;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key)
    {
        _values.Remove(key);
        return Task.CompletedTask;
    }

    public IReadOnlyCollection<string> Keys => _values.Keys;
}

public sealed class FakeDeviceDetails : IDeviceDetails
{
    public DeviceDescription Description { get; set; } = new("Android 14 (API 34)", "Google Pixel 8");

    public Task<DeviceDescription> DescribeAsync() => Task.FromResult(Description);
}

/// <summary>The launcher icon (#165): not supported by default, like the web app.</summary>
public sealed class FakeAppIconSwitcher : IAppIconSwitcher
{
    public bool IsSupported { get; set; }

    public string Current { get; set; } = Core.Services.AppIcons.DefaultId;

    public void Use(string id) => Current = id;
}

/// <summary>Remembers the looks the splash was asked to use (#178).</summary>
public sealed class FakeSplashLook : ISplashLook
{
    public List<string?> Used { get; } = [];

    public void Use(string? lookId) => Used.Add(lookId);
}

/// <summary>A step counter (#193): none by default, like the web app; tests turn it on and set what it reads.</summary>
public sealed class FakeStepCounter : IStepCounter
{
    public bool IsSupported { get; set; }

    public bool HasAccess { get; set; }

    /// <summary>What the user answers when asked.</summary>
    public bool Allows { get; set; } = true;

    public int Asked { get; private set; }

    public Core.Services.StepReading? Reading { get; set; }

    public Task<bool> RequestAccessAsync()
    {
        Asked++;
        HasAccess |= Allows;
        return Task.FromResult(HasAccess);
    }

    public Task<Core.Services.StepReading?> ReadAsync() => Task.FromResult(Reading);
}
