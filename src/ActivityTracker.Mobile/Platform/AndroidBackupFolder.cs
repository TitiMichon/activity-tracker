using ActivityTracker.UI.Platform;
using Android.Content;
using Android.Provider;
using AndroidX.Core.Content;
using System.Runtime.Versioning;
using AndroidUri = Android.Net.Uri;

namespace ActivityTracker.Mobile.Platform;

/// <summary>
/// Backups in Documents/Activity Tracker in the phone storage (#128): outside the app's private folder, so they stay when
/// the app is uninstalled. From Android 10 the files go through MediaStore, which needs no permission for files the app
/// creates (after a reinstall the app no longer sees the older ones: Restore backup picks them with the system picker).
/// Android 8 and 9 write the folder directly, with the storage permission asked when the user backs up.
/// </summary>
public sealed class AndroidBackupFolder(Context? context = null) : IBackupFolder
{
    public const string FolderId = "documents";
    private const string SubFolder = "Activity Tracker";
    private const string JsonMimeType = "application/json";

    private static readonly string RelativePath = $"{Android.OS.Environment.DirectoryDocuments}/{SubFolder}/";

    private Context Context => context ?? global::Android.App.Application.Context;

    private ContentResolver Resolver => Context.ContentResolver ?? throw new BackupFolderException("Android storage is not available.");

    [SupportedOSPlatformGuard("android29.0")]
    private static bool UsesMediaStore => OperatingSystem.IsAndroidVersionAtLeast(29);

    public bool IsSupported => true;

    public BackupFolderChoice? Default { get; } = new(FolderId, $"Documents/{SubFolder}");

    public async Task RequestAccessAsync()
    {
        if (!UsesMediaStore)
        {
            await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<Permissions.StorageWrite>);
        }
    }

    public Task WriteAsync(string folder, string fileName, string content) => Task.Run(() =>
    {
        try
        {
            if (UsesMediaStore)
            {
                WriteMediaStore(fileName, content);
            }
            else
            {
                File.WriteAllText(Path.Combine(LegacyFolder(create: true), fileName), content);
            }
        }
        catch (Exception ex) when (ex is Java.Lang.SecurityException or UnauthorizedAccessException or IOException or Java.IO.IOException)
        {
            throw new BackupFolderException(UsesMediaStore
                ? "The backup could not be written to Documents. Check the phone storage."
                : "Allow Activity Tracker to use the storage, then tap Backup now.", ex);
        }
    });

    public Task<IReadOnlyList<string>> ListAsync(string folder) => Task.Run<IReadOnlyList<string>>(() =>
        UsesMediaStore
            ? Files().Select(f => f.Name).ToList()
            : Directory.Exists(LegacyFolder(create: false))
                ? Directory.GetFiles(LegacyFolder(create: false)).Select(Path.GetFileName).OfType<string>().ToList()
                : []);

    public Task DeleteAsync(string folder, string fileName) => Task.Run(() =>
    {
        if (UsesMediaStore)
        {
            if (Files().FirstOrDefault(f => f.Name == fileName).Uri is { } uri)
            {
                Resolver.Delete(uri, null, null);
            }
        }
        else
        {
            File.Delete(Path.Combine(LegacyFolder(create: false), fileName));
        }
    });

    [SupportedOSPlatform("android29.0")]
    private static AndroidUri Collection => MediaStore.Files.GetContentUri(MediaStore.VolumeExternalPrimary)!;

    /// <summary>Replaces the file of the same name the app made (the same day), or adds a new one.</summary>
    [SupportedOSPlatform("android29.0")]
    private void WriteMediaStore(string fileName, string content)
    {
        var uri = Files().FirstOrDefault(f => f.Name == fileName).Uri;
        if (uri is null)
        {
            var values = new ContentValues();
            values.Put(MediaStore.IMediaColumns.DisplayName, fileName);
            values.Put(MediaStore.IMediaColumns.MimeType, JsonMimeType);
            values.Put(MediaStore.IMediaColumns.RelativePath, RelativePath);
            values.Put(MediaStore.IMediaColumns.IsPending, 1);
            uri = Resolver.Insert(Collection, values) ?? throw new BackupFolderException("Android refused the backup file.");
        }

        using (var stream = Resolver.OpenOutputStream(uri, "wt") ?? throw new BackupFolderException("The backup file could not be opened."))
        using (var writer = new StreamWriter(stream))
        {
            writer.Write(content);
        }

        var done = new ContentValues();
        done.Put(MediaStore.IMediaColumns.IsPending, 0);
        Resolver.Update(uri, done, null, null);
    }

    /// <summary>The app's files in the folder: MediaStore only lists the ones this installation made.</summary>
    [SupportedOSPlatform("android29.0")]
    private List<(string Name, AndroidUri Uri)> Files()
    {
        string[] columns = [IBaseColumns.Id, MediaStore.IMediaColumns.DisplayName];
        var result = new List<(string, AndroidUri)>();
        using var cursor = Resolver.Query(Collection, columns, $"{MediaStore.IMediaColumns.RelativePath} = ?", [RelativePath], null);
        while (cursor?.MoveToNext() == true)
        {
            var name = cursor.GetString(1);
            if (name is not null)
            {
                result.Add((name, ContentUris.WithAppendedId(Collection, cursor.GetLong(0))));
            }
        }

        return result;
    }

    private string LegacyFolder(bool create)
    {
        if (create && ContextCompat.CheckSelfPermission(Context, Android.Manifest.Permission.WriteExternalStorage) != Android.Content.PM.Permission.Granted)
        {
            throw new UnauthorizedAccessException("No storage permission.");
        }

#pragma warning disable CA1422 // Android 8 and 9 only
        var documents = Android.OS.Environment.GetExternalStoragePublicDirectory(Android.OS.Environment.DirectoryDocuments)!.AbsolutePath;
#pragma warning restore CA1422
        var path = Path.Combine(documents, SubFolder);
        if (create)
        {
            Directory.CreateDirectory(path);
        }

        return path;
    }
}
