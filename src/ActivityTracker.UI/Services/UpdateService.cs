using System.Globalization;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.UI.Services;

/// <summary>
/// Looks for a newer version of the app (at start, at most every <see cref="CheckInterval"/>, or on demand)
/// and installs it through the platform. Does nothing where the platform cannot install updates (web app).
/// </summary>
public sealed class UpdateService(IReleaseSource releases, IAppUpdater updater, IKeyValueStorage storage, TimeProvider time, IDiagnosticLog? log = null)
{
    public const string ChannelKey = "activity-tracker:update-channel";
    public const string LastCheckKey = "activity-tracker:update-last-check";
    public const string DismissedKey = "activity-tracker:update-dismissed";

    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    private bool _started;
    private string? _dismissed;

    public event Action? Changed;

    /// <summary>Version of the running app (settable for tests).</summary>
    public string CurrentVersion { get; set; } = AppInfo.Version;

    public bool IsSupported => updater.IsSupported;

    public UpdateChannel Channel { get; private set; } = UpdateChannel.Stable;

    /// <summary>A newer version on the chosen channel, found by the last check.</summary>
    public AppRelease? Available { get; private set; }

    /// <summary>True when <see cref="Available"/> was put off with "Later" (until a newer one comes).</summary>
    public bool IsDismissed => Available is not null && Available.Tag == _dismissed;

    public DateTimeOffset? LastCheck { get; private set; }

    public string? Error { get; private set; }

    /// <summary>The underlying reason when GitHub could not be reached (e.g. "Unable to resolve host"), to help find the cause.</summary>
    public string? ErrorDetail { get; private set; }

    /// <summary>Shown when the system refuses network access to the app itself (EPERM), whatever the host.</summary>
    public const string NetworkBlockedMessage =
        "Android does not let Activity Tracker use the internet. In the app's settings, check Mobile data & Wi-Fi " +
        "(allow Wi-Fi, mobile data and background data) and Battery (not Restricted). " +
        "A VPN with \"Block connections without VPN\", a firewall or an ad-blocking app can also block it.";

    /// <summary>True when the last check failed because the system blocks the app's network access (see <see cref="NetworkBlockedMessage"/>).</summary>
    public bool NetworkBlocked { get; private set; }

    /// <summary>Opens the app's system settings, where its network access can be allowed. False where there is no such screen.</summary>
    public Task<bool> OpenAppSettingsAsync() => updater.OpenAppSettingsAsync();

    /// <summary>"Operation not permitted" from the system resolver or socket: the app's network access is blocked.</summary>
    public static bool IsNetworkBlocked(Exception ex)
    {
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            if (e.Message.Contains("EPERM", StringComparison.Ordinal) || (e is GitHubUnreachableException u && u.Details.Contains("EPERM", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Shown when neither api.github.com nor github.com answered.</summary>
    public const string UnreachableMessage =
        "Could not reach GitHub. Check your connection, and that the app may use Wi-Fi and mobile data " +
        "(phone Settings → Apps → Activity Tracker). A VPN, an ad-blocker or Private DNS can also block it.";

    /// <summary>Where the published versions can be downloaded by hand, from the browser.</summary>
    public const string ReleasesPage = "https://github.com/" + GitHubReleases.Repository + "/releases/latest";

    /// <summary>A step the user has to take (not an error), e.g. allowing installs the first time.</summary>
    public string? Hint { get; private set; }

    public bool IsChecking { get; private set; }

    public bool IsInstalling { get; private set; }

    /// <summary>Download progress from 0 to 1 while installing.</summary>
    public double Progress { get; private set; }

    private SemVersion Current => SemVersion.TryParse(CurrentVersion, out var v) ? v : SemVersion.Parse("0.0.0");

    /// <summary>Loads the settings and checks for updates if the last check is old enough. Safe to call more than once.</summary>
    public async Task StartAsync()
    {
        if (_started || !IsSupported)
        {
            return;
        }

        _started = true;
        Channel = Enum.TryParse<UpdateChannel>(await storage.GetAsync(ChannelKey), out var channel) ? channel : AppUpdates.DefaultChannel(Current);
        _dismissed = await storage.GetAsync(DismissedKey);
        LastCheck = DateTimeOffset.TryParse(await storage.GetAsync(LastCheckKey), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var last) ? last : null;
        Changed?.Invoke();

        if (LastCheck is null || time.GetUtcNow() - LastCheck >= CheckInterval)
        {
            await CheckAsync();
        }
    }

    /// <summary>Asks GitHub for the published versions. Errors are kept in <see cref="Error"/>, never thrown.</summary>
    public async Task CheckAsync()
    {
        if (!IsSupported || IsChecking)
        {
            return;
        }

        IsChecking = true;
        Error = null;
        ErrorDetail = null;
        NetworkBlocked = false;
        Changed?.Invoke();
        try
        {
            var all = await releases.GetReleasesAsync();
            Available = AppUpdates.Newest(all, Current, Channel);
            LastCheck = time.GetUtcNow();
            await storage.SetAsync(LastCheckKey, LastCheck.Value.ToString("O", CultureInfo.InvariantCulture));
            log?.Info("update", $"Check v{CurrentVersion} ({Channel}): {(Available is { } a ? $"v{a.Version} available" : "up to date")}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            if (IsNetworkBlocked(ex))
            {
                Error = NetworkBlockedMessage;
                ErrorDetail = ex is GitHubUnreachableException blocked ? blocked.Details : Innermost(ex).Message;
                NetworkBlocked = true;
            }
            else if (ex is GitHubUnreachableException unreachable)
            {
                Error = UnreachableMessage;
                ErrorDetail = unreachable.Details;
            }
            else if (ex is HttpRequestException { StatusCode: null } or TaskCanceledException)
            {
                Error = "Could not reach GitHub. Check your connection.";
                ErrorDetail = ex is TaskCanceledException ? "No answer within 20 seconds." : Innermost(ex).Message;
            }
            else
            {
                Error = ex.Message;
            }

            log?.Warn("update", $"Check v{CurrentVersion} ({Channel}) failed", ex);
        }
        finally
        {
            IsChecking = false;
            Changed?.Invoke();
        }
    }

    private static Exception Innermost(Exception ex)
    {
        while (ex.InnerException is { } inner)
        {
            ex = inner;
        }

        return ex;
    }

    /// <summary>Saves the channel and checks again with it.</summary>
    public async Task SetChannelAsync(UpdateChannel channel)
    {
        Channel = channel;
        await storage.SetAsync(ChannelKey, channel.ToString());
        await CheckAsync();
    }

    /// <summary>"Later": hides the banner until a newer version is published.</summary>
    public async Task DismissAsync()
    {
        if (Available is null)
        {
            return;
        }

        _dismissed = Available.Tag;
        await storage.SetAsync(DismissedKey, _dismissed);
        Changed?.Invoke();
    }

    /// <summary>Downloads <see cref="Available"/> and opens the system installer. Errors are kept in <see cref="Error"/>.</summary>
    public async Task InstallAsync()
    {
        if (Available is not { } release || IsInstalling)
        {
            return;
        }

        IsInstalling = true;
        Progress = 0;
        Error = null;
        Hint = null;
        Changed?.Invoke();
        try
        {
            await updater.InstallAsync(release, new Progress<double>(p =>
            {
                Progress = p;
                Changed?.Invoke();
            }));
            log?.Info("update", $"Install v{release.Version}: installer opened");
        }
        catch (InstallPermissionNeededException ex)
        {
            Hint = ex.Message;
            log?.Info("update", $"Install v{release.Version}: permission to install apps needed");
        }
        catch (Exception ex)
        {
            // Network, storage or the platform installer: shown to the user, never allowed to break the page.
            Error = $"The update could not be installed: {ex.Message}";
            log?.Error("update", $"Install v{release.Version} failed", ex);
        }
        finally
        {
            IsInstalling = false;
            Changed?.Invoke();
        }
    }
}
