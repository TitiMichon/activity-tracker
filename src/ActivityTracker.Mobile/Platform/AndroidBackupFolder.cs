using ActivityTracker.UI.Platform;
using Android.Content;
using Android.Provider;
using AndroidUri = Android.Net.Uri;

namespace ActivityTracker.Mobile.Platform;

/// <summary>
/// Backup folder through the Storage Access Framework: the user picks any folder a documents provider offers
/// (phone storage, Downloads, Google Drive...) with ACTION_OPEN_DOCUMENT_TREE, and the app keeps a persisted
/// read/write permission on it, so it can write there later, even from the background alarm.
/// The folder id is the tree URI.
/// </summary>
public sealed class AndroidBackupFolder(Context? context = null) : IBackupFolder
{
    private const string JsonMimeType = "application/json";

    private Context Context => context ?? global::Android.App.Application.Context;

    private ContentResolver Resolver => Context.ContentResolver ?? throw new BackupFolderException("Android storage is not available.");

    public bool IsSupported => true;

    public async Task<BackupFolderChoice?> PickAsync()
    {
        var tree = await MainActivity.PickFolderAsync();
        if (tree is null)
        {
            return null;
        }

        const ActivityFlags access = ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission;
        Resolver.TakePersistableUriPermission(tree, access);

        // Only one folder is used: release the permissions of folders chosen before.
        foreach (var old in Resolver.PersistedUriPermissions)
        {
            if (old.Uri is { } uri && !uri.Equals(tree))
            {
                Resolver.ReleasePersistableUriPermission(uri, access);
            }
        }

        return new BackupFolderChoice(tree.ToString()!, DisplayName(tree) ?? "Chosen folder");
    }

    public Task WriteAsync(string folder, string fileName, string content) => Task.Run(() =>
    {
        var tree = Tree(folder);
        try
        {
            // Replace today's file rather than letting the provider add "name (1).json".
            if (FindChild(tree, fileName) is { } existing)
            {
                DocumentsContract.DeleteDocument(Resolver, existing);
            }

            var file = DocumentsContract.CreateDocument(Resolver, FolderDocument(tree), JsonMimeType, fileName)
                ?? throw new BackupFolderException("The backup folder refused the new file. Choose the folder again.");
            using var stream = Resolver.OpenOutputStream(file, "w") ?? throw new BackupFolderException("The backup file could not be opened.");
            using var writer = new StreamWriter(stream);
            writer.Write(content);
        }
        catch (Exception ex) when (ex is Java.Lang.SecurityException or Java.IO.FileNotFoundException or Java.Lang.IllegalArgumentException)
        {
            throw new BackupFolderException("The backup folder can no longer be used (moved, deleted or access removed). Choose it again.", ex);
        }
    });

    public Task<IReadOnlyList<string>> ListAsync(string folder) =>
        Task.Run<IReadOnlyList<string>>(() => Children(Tree(folder)).Select(c => c.Name).ToList());

    public Task DeleteAsync(string folder, string fileName) => Task.Run(() =>
    {
        if (FindChild(Tree(folder), fileName) is { } file)
        {
            DocumentsContract.DeleteDocument(Resolver, file);
        }
    });

    private static AndroidUri Tree(string folder) => AndroidUri.Parse(folder) ?? throw new BackupFolderException("Choose the backup folder again.");

    private static AndroidUri FolderDocument(AndroidUri tree) =>
        DocumentsContract.BuildDocumentUriUsingTree(tree, DocumentsContract.GetTreeDocumentId(tree))!;

    private AndroidUri? FindChild(AndroidUri tree, string name) =>
        Children(tree).FirstOrDefault(c => c.Name == name).Uri;

    private List<(string Name, AndroidUri Uri)> Children(AndroidUri tree)
    {
        var children = DocumentsContract.BuildChildDocumentsUriUsingTree(tree, DocumentsContract.GetTreeDocumentId(tree))!;
        string[] columns = [DocumentsContract.Document.ColumnDocumentId, DocumentsContract.Document.ColumnDisplayName];
        var result = new List<(string, AndroidUri)>();
        using var cursor = Resolver.Query(children, columns, null, null, null);
        while (cursor?.MoveToNext() == true)
        {
            var id = cursor.GetString(0);
            var name = cursor.GetString(1);
            if (id is not null && name is not null)
            {
                result.Add((name, DocumentsContract.BuildDocumentUriUsingTree(tree, id)!));
            }
        }

        return result;
    }

    private string? DisplayName(AndroidUri tree)
    {
        try
        {
            using var cursor = Resolver.Query(FolderDocument(tree), [DocumentsContract.Document.ColumnDisplayName], null, null, null);
            return cursor?.MoveToFirst() == true ? cursor.GetString(0) : null;
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }
}
