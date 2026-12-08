using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ActivityTracker.Core.Sync;

namespace ActivityTracker.UI.Sync;

public enum RelayStatus
{
    /// <summary>The mailbox holds data: <see cref="RelayRead.Version"/> and <see cref="RelayRead.Data"/>.</summary>
    Found,

    /// <summary>Nothing newer than the version asked for.</summary>
    NotModified,

    /// <summary>The mailbox is empty.</summary>
    Empty,
}

public sealed record RelayRead(RelayStatus Status, long Version = 0, string? Data = null);

/// <param name="Written">False when another device wrote first: <see cref="Version"/> is then the latest version.</param>
public sealed record RelayWrite(bool Written, long Version);

/// <summary>The sync mailbox (#213): holds the latest encrypted data of a group of linked devices.</summary>
public interface ISyncRelay
{
    Task<RelayRead> ReadAsync(SyncKey key, long? after, CancellationToken cancellationToken = default);

    /// <summary>Writes on top of <paramref name="baseVersion"/>, only if it is still the latest version.</summary>
    Task<RelayWrite> WriteAsync(SyncKey key, long baseVersion, string data, CancellationToken cancellationToken = default);
}

/// <summary>The relay on Cloudflare (relay/ in the repository).</summary>
public sealed class HttpSyncRelay(HttpClient http) : ISyncRelay
{
    public const string Address = "https://activity-tracker-sync.activity-tracker-sync.workers.dev/";

    public static HttpClient CreateClient() => new() { BaseAddress = new Uri(Address), Timeout = TimeSpan.FromSeconds(30) };

    public async Task<RelayRead> ReadAsync(SyncKey key, long? after, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Get, key, after is { } a ? $"?after={a}" : "");
        using var response = await http.SendAsync(request, cancellationToken);
        switch (response.StatusCode)
        {
            case HttpStatusCode.NotFound:
                return new RelayRead(RelayStatus.Empty);
            case HttpStatusCode.NoContent:
                return new RelayRead(RelayStatus.NotModified, after ?? 0);
        }

        response.EnsureSuccessStatusCode();
        var box = await response.Content.ReadFromJsonAsync<Box>(cancellationToken);
        return new RelayRead(RelayStatus.Found, box!.Version, box.Data);
    }

    public async Task<RelayWrite> WriteAsync(SyncKey key, long baseVersion, string data, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Put, key);
        request.Content = JsonContent.Create(new { @base = baseVersion, data });
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Conflict)
        {
            response.EnsureSuccessStatusCode();
        }

        var box = await response.Content.ReadFromJsonAsync<Box>(cancellationToken);
        return new RelayWrite(response.IsSuccessStatusCode, box!.Version);
    }

    private static HttpRequestMessage Request(HttpMethod method, SyncKey key, string query = "")
    {
        var request = new HttpRequestMessage(method, $"v1/rooms/{key.Room}{query}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Token);
        return request;
    }

    private sealed record Box(long Version, string? Data);
}
