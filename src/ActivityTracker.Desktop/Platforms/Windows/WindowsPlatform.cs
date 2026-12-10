using System.Diagnostics;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.Desktop;

/// <summary>
/// The Windows app's own platform services (#308): the browser's run JavaScript in the page, which services living
/// outside it can't reach here. Files go to Documents/Activity Tracker, like the Android app's backups.
/// </summary>
public static class WindowsFolders
{
    public const string Name = "Documents/Activity Tracker";

    public static string Documents => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Activity Tracker");
}

/// <summary>Saves the file in Documents/Activity Tracker and shows it in the Explorer.</summary>
public sealed class WindowsFileExporter : IFileExporter
{
    public async Task ExportAsync(string fileName, string contentType, string content)
    {
        Directory.CreateDirectory(WindowsFolders.Documents);
        var path = Path.Combine(WindowsFolders.Documents, fileName);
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

/// <summary>Backups written on their own in Documents/Activity Tracker, kept when the app is deleted.</summary>
public sealed class WindowsBackupFolder : IBackupFolder
{
    public const string FolderId = "documents";

    public bool IsSupported => true;

    public BackupFolderChoice? Default { get; } = new(FolderId, WindowsFolders.Name);

    public Task RequestAccessAsync() => Task.CompletedTask;

    public async Task WriteAsync(string folder, string fileName, string content)
    {
        try
        {
            Directory.CreateDirectory(WindowsFolders.Documents);
            await File.WriteAllTextAsync(Path.Combine(WindowsFolders.Documents, fileName), content);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BackupFolderException($"{WindowsFolders.Name} can't be written: {ex.Message}", ex);
        }
    }

    public Task<IReadOnlyList<string>> ListAsync(string folder) => Task.FromResult<IReadOnlyList<string>>(
        Directory.Exists(WindowsFolders.Documents)
            ? Directory.GetFiles(WindowsFolders.Documents).Select(f => Path.GetFileName(f)!).ToList()
            : []);

    public Task DeleteAsync(string folder, string fileName)
    {
        File.Delete(Path.Combine(WindowsFolders.Documents, fileName));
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
