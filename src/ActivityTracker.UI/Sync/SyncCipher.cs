using ActivityTracker.Core.Sync;
using Microsoft.JSInterop;

namespace ActivityTracker.UI.Sync;

/// <summary>Encrypts what goes to the relay with the linked devices' key (AES-256-GCM), so the relay can't read it.</summary>
public interface ISyncCipher
{
    Task<string> EncryptAsync(SyncKey key, string text);

    /// <summary>Null when the data was not encrypted with this key (or was damaged).</summary>
    Task<string?> DecryptAsync(SyncKey key, string data);
}

/// <summary>WebCrypto, in the browser and in the Android app's web view (.NET has no AES-GCM in the browser).</summary>
public sealed class BrowserSyncCipher(IJSRuntime js) : ISyncCipher
{
    public async Task<string> EncryptAsync(SyncKey key, string text) =>
        await js.InvokeAsync<string>("tracker.syncEncrypt", key.Base64, text);

    public async Task<string?> DecryptAsync(SyncKey key, string data) =>
        await js.InvokeAsync<string?>("tracker.syncDecrypt", key.Base64, data);
}
