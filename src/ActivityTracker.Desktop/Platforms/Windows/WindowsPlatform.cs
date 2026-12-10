using System.Diagnostics;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.Desktop;

/// <summary>
/// The Windows app's own platform services (#308): the browser's run JavaScript in the page, which services living
/// outside it can't reach here. Files go to Documents/Activity Tracker, like the Android app's backups.
/// </summary>
public static class WindowsFolders
{
    private static readonly Lazy<(string Path, string Name)> Chosen = new(Choose);

    /// <summary>Where the files go: Documents/Activity Tracker, or Downloads/Activity Tracker when Windows protects Documents.</summary>
    public static string Folder => Chosen.Value.Path;

    /// <summary>The folder's name, shown in Settings.</summary>
    public static string Name => Chosen.Value.Name;

    /// <summary>
    /// Documents when the app can write there. Windows' controlled folder access (ransomware protection) keeps apps it
    /// doesn't know out of Documents (#317): Downloads then, which it leaves open.
    /// </summary>
    private static (string, string) Choose()
    {
        var documents = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Activity Tracker");
        try
        {
            Directory.CreateDirectory(documents);
            var probe = System.IO.Path.Combine(documents, ".write-test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return (documents, "Documents/Activity Tracker");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var downloads = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Activity Tracker");
            return (downloads, "Downloads/Activity Tracker");
        }
    }
}

/// <summary>Saves the file in the app's folder (<see cref="WindowsFolders"/>) and shows it in the Explorer.</summary>
public sealed class WindowsFileExporter : IFileExporter
{
    public async Task ExportAsync(string fileName, string contentType, string content)
    {
        Directory.CreateDirectory(WindowsFolders.Folder);
        var path = Path.Combine(WindowsFolders.Folder, fileName);
        await File.WriteAllTextAsync(path, content);
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
    }
}

/// <summary>Windows version and the computer's model, for the header of a sent log (#88).</summary>
public sealed class WindowsDeviceDetails : IDeviceDetails
{
    public Task<DeviceDescription> DescribeAsync()
    {
        var device = DeviceInfo.Current;
        var model = $"{device.Manufacturer} {device.Model}".Trim();
        return Task.FromResult(new DeviceDescription($"Windows {Environment.OSVersion.Version}", model.Length == 0 ? null : model));
    }
}

/// <summary>Backups written on their own in the app's folder (<see cref="WindowsFolders"/>), kept when the app is deleted.</summary>
public sealed class WindowsBackupFolder : IBackupFolder
{
    public const string FolderId = "documents";

    public bool IsSupported => true;

    public BackupFolderChoice? Default => new(FolderId, WindowsFolders.Name);

    public Task RequestAccessAsync() => Task.CompletedTask;

    public async Task WriteAsync(string folder, string fileName, string content)
    {
        try
        {
            Directory.CreateDirectory(WindowsFolders.Folder);
            await File.WriteAllTextAsync(Path.Combine(WindowsFolders.Folder, fileName), content);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BackupFolderException($"{WindowsFolders.Name} can't be written: {ex.Message}", ex);
        }
    }

    public Task<IReadOnlyList<string>> ListAsync(string folder) => Task.FromResult<IReadOnlyList<string>>(
        Directory.Exists(WindowsFolders.Folder)
            ? Directory.GetFiles(WindowsFolders.Folder).Select(f => Path.GetFileName(f)!).ToList()
            : []);

    public Task DeleteAsync(string folder, string fileName)
    {
        File.Delete(Path.Combine(WindowsFolders.Folder, fileName));
        return Task.CompletedTask;
    }
}

/// <summary>No system notifications yet: reminders show while the app is open.</summary>
public sealed class NoNotificationPlatform : INotificationPlatform
{
    public Task<string> PermissionAsync() => Task.FromResult("unsupported");

    public Task<string> RequestPermissionAsync() => Task.FromResult("unsupported");

    public Task ShowAsync(string title, string message) => Task.CompletedTask;
}
