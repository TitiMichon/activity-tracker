using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;

namespace ActivityTracker.Desktop;

/// <summary>
/// Updates the Windows app by itself (#309): downloads the release's zip, unpacks it, and leaves a small script that
/// waits for the app to close, copies the new files over it and starts it again. An exe can't replace itself while it
/// runs. The data stays in the user's app data folder, untouched.
/// </summary>
public sealed class WindowsAppUpdater(DesktopAppWindow window) : IAppUpdater
{
    private static readonly HttpClient Http = CreateClient();

    public bool IsSupported => true;

    public async Task InstallAsync(AppRelease release, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var folder = Path.Combine(Path.GetTempPath(), "ActivityTracker-update");
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true); // an older try
        }

        var files = Path.Combine(folder, "files");
        Directory.CreateDirectory(files);
        var zip = Path.Combine(folder, "update.zip");

        using (var response = await Http.GetAsync(GitHubReleaseFeed.WindowsZipUrl(release.Tag), HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength;
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var target = File.Create(zip);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                done += read;
                if (total > 0)
                {
                    progress?.Report((double)done / total.Value);
                }
            }
        }

        await Task.Run(() => ZipFile.ExtractToDirectory(zip, files), cancellationToken);
        if (!File.Exists(Path.Combine(files, ExeName)))
        {
            throw new InvalidOperationException($"v{release.Version}'s zip has no {ExeName}.");
        }

        var app = AppContext.BaseDirectory.TrimEnd('\\', '/');
        var script = Path.Combine(folder, "update.cmd");
        await File.WriteAllTextAsync(script, Script(Environment.ProcessId, folder, app), cancellationToken);
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{script}\"") { CreateNoWindow = true, UseShellExecute = false });

        await MainThread.InvokeOnMainThreadAsync(window.Quit);
    }

    private const string ExeName = "ActivityTracker.Desktop.exe";

    /// <summary>Waits for the app to close, copies the new files over it, starts it again and cleans up.</summary>
    private static string Script(int processId, string folder, string app) => $"""
        @echo off
        :wait
        tasklist /FI "PID eq {processId}" 2>nul | find " {processId} " >nul
        if not errorlevel 1 (
          ping -n 2 127.0.0.1 >nul
          goto wait
        )
        rem Its web view closes a moment later: the new app would find it still in use (#323).
        ping -n 4 127.0.0.1 >nul
        robocopy "{Path.Combine(folder, "files")}" "{app}" /E /R:10 /W:1 /NFL /NDL /NJH /NJS >nul
        start "" "{Path.Combine(app, ExeName)}"
        (goto) 2>nul & rd /s /q "{folder}"
        """;

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ActivityTracker", ActivityTracker.UI.Services.AppInfo.Version));
        return http;
    }
}
