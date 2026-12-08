using ActivityTracker.Core.Sync;
using ActivityTracker.UI.Sync;

namespace ActivityTracker.Web.Tests;

/// <summary>The relay's mailboxes in memory, with the same rules (relay/src/mailbox.js).</summary>
public sealed class FakeSyncRelay : ISyncRelay
{
    private readonly Dictionary<string, (long Version, string Data)> _boxes = [];

    public int Writes { get; private set; }

    public Exception? Failure { get; set; }

    public long VersionOf(SyncKey key) => _boxes.TryGetValue(key.Room, out var box) ? box.Version : 0;

    public Task<RelayRead> ReadAsync(SyncKey key, long? after, CancellationToken cancellationToken = default)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        if (!_boxes.TryGetValue(key.Room, out var box))
        {
            return Task.FromResult(new RelayRead(RelayStatus.Empty));
        }

        return Task.FromResult(after is { } a && box.Version <= a
            ? new RelayRead(RelayStatus.NotModified, a)
            : new RelayRead(RelayStatus.Found, box.Version, box.Data));
    }

    public Task<RelayWrite> WriteAsync(SyncKey key, long baseVersion, string data, CancellationToken cancellationToken = default)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        var version = VersionOf(key);
        if (baseVersion != version)
        {
            return Task.FromResult(new RelayWrite(false, version));
        }

        _boxes[key.Room] = (version + 1, data);
        Writes++;
        return Task.FromResult(new RelayWrite(true, version + 1));
    }
}

/// <summary>"Encrypts" by tagging the text with the key, so a wrong key can't read it.</summary>
public sealed class FakeSyncCipher : ISyncCipher
{
    public Task<string> EncryptAsync(SyncKey key, string text) => Task.FromResult($"{key.Room}|{text}");

    public Task<string?> DecryptAsync(SyncKey key, string data) =>
        Task.FromResult(data.StartsWith(key.Room + "|", StringComparison.Ordinal) ? data[(key.Room.Length + 1)..] : null);
}
