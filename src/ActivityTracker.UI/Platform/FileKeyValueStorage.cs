using System.Text;

namespace ActivityTracker.UI.Platform;

/// <summary>
/// One file per key in a directory (native apps: the app's private data folder).
/// Writes go to a temporary file first so a crash never leaves half-written data, one at a time and each with its own
/// temporary file, so quick saves in a row never collide (#138).
/// </summary>
public sealed class FileKeyValueStorage(string directory) : IKeyValueStorage
{
    private readonly SemaphoreSlim _writing = new(1, 1);

    public string PathFor(string key)
    {
        var name = new StringBuilder(key.Length);
        foreach (var c in key)
        {
            name.Append(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_');
        }

        return Path.Combine(directory, name + ".json");
    }

    public async Task<string?> GetAsync(string key)
    {
        var path = PathFor(key);
        return File.Exists(path) ? await File.ReadAllTextAsync(path) : null;
    }

    public async Task SetAsync(string key, string value)
    {
        await _writing.WaitAsync();
        try
        {
            Directory.CreateDirectory(directory);
            var path = PathFor(key);
            var temp = $"{path}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllTextAsync(temp, value);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            _writing.Release();
        }
    }

    public Task RemoveAsync(string key)
    {
        File.Delete(PathFor(key)); // no error when missing
        return Task.CompletedTask;
    }
}
