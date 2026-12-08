using System.Text.Json;
using System.Text.Json.Nodes;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.Core.Sync;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;

namespace ActivityTracker.UI.Sync;

/// <summary>What the other device holds, shown before joining it (#214).</summary>
public sealed record SyncPreview(int Activities, int Entries, int Tasks);

/// <summary>
/// Keeps this device's data in sync with linked devices (#49, #214) through the relay (#213). The mailbox holds the
/// group's latest data, encrypted; each sync reads it when it changed, merges it with this device's data from the copy
/// both last had (<see cref="DataMerge"/>), and writes the result back when it differs.
/// </summary>
public sealed class SyncService : IDisposable
{
    /// <summary>Where the link is kept: the code, the last synced version and copy.</summary>
    public const string StateKey = "sync";

    /// <summary>How long after a change the data is sent.</summary>
    public static readonly TimeSpan SendDelay = TimeSpan.FromSeconds(3);

    private readonly TrackerService _tracker;
    private readonly RestorePointService _history;
    private readonly ISyncRelay _relay;
    private readonly ISyncCipher _cipher;
    private readonly IKeyValueStorage _storage;
    private readonly TimeProvider _time;
    private readonly IDiagnosticLog? _log;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private SyncState? _state;
    private bool _loaded;
    private bool _applying;
    private CancellationTokenSource? _pending;
    private (SyncKey Key, RelayRead Read, string Json)? _preview;

    public SyncService(TrackerService tracker, RestorePointService history, ISyncRelay relay, ISyncCipher cipher,
        IKeyValueStorage storage, TimeProvider time, IDiagnosticLog? log = null)
    {
        (_tracker, _history, _relay, _cipher, _storage, _time, _log) = (tracker, history, relay, cipher, storage, time, log);
        _tracker.Changed += OnTrackerChanged;
    }

    public event Action? Changed;

    public bool IsLinked => _state is not null;

    /// <summary>The link code, to show again for another device.</summary>
    public string? Code => _state?.Code;

    public DateTime? LastSync => _state?.LastSync;

    public bool IsSyncing { get; private set; }

    /// <summary>Why the last sync failed, for the user.</summary>
    public string? Error { get; private set; }

    /// <summary>Another device wrote with a newer app: this one must update before it can sync.</summary>
    public bool NeedsUpdate { get; private set; }

    public async Task LoadAsync()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        var text = await _storage.GetAsync(StateKey);
        try
        {
            _state = string.IsNullOrEmpty(text) ? null : JsonSerializer.Deserialize<SyncState>(text, TrackerJson.Options);
        }
        catch (JsonException)
        {
            _state = null;
        }

        Changed?.Invoke();
    }

    /// <summary>Starts a link from this device: a new key, and this device's data in a new mailbox. Returns the code to show.</summary>
    public async Task<string> StartLinkAsync()
    {
        await LoadAsync();
        await _tracker.EnsureLoadedAsync();
        var key = SyncKey.Create();
        var json = _tracker.Export();
        var now = Now;
        var written = await _relay.WriteAsync(key, 0, await SealAsync(key, json, now));
        await SaveAsync(new SyncState { Code = key.Code, Version = written.Version, Synced = RestorePoints.Compress(json), LastSync = now });
        _log?.Info("sync", "Link started");
        return key.Code;
    }

    /// <summary>Reads the data of the devices behind a code, before joining them. Null when the code is not valid.</summary>
    /// <exception cref="SyncException">The other devices' data can't be read here.</exception>
    public async Task<SyncPreview?> PreviewAsync(string code)
    {
        if (SyncKey.Parse(code) is not { } key)
        {
            return null;
        }

        var read = await _relay.ReadAsync(key, null);
        if (read.Status != RelayStatus.Found)
        {
            throw new SyncException("No device is linked with this code yet. Show the code again on the other device.");
        }

        var envelope = await OpenAsync(key, read.Data!);
        var json = ReadData(envelope).ToJsonString();
        _preview = (key, read, json);
        var data = TrackerJson.Deserialize(json);
        return new SyncPreview(data.Activities.Count, data.Entries.Count, data.Tasks.Count);
    }

    /// <summary>
    /// Joins the devices of the last <see cref="PreviewAsync"/>: this device takes their data (kept in the history, to
    /// undo) or gives them its own.
    /// </summary>
    public async Task JoinAsync(bool keepTheirs)
    {
        await LoadAsync();
        var (key, read, theirs) = _preview ?? throw new InvalidOperationException("Preview the code first.");
        _preview = null;
        await _tracker.EnsureLoadedAsync();
        var now = Now;
        string synced;
        long version;
        if (keepTheirs)
        {
            await ApplyAsync(theirs);
            (synced, version) = (theirs, read.Version);
        }
        else
        {
            synced = _tracker.Export();
            var written = await _relay.WriteAsync(key, read.Version, await SealAsync(key, synced, now));
            if (!written.Written)
            {
                throw new SyncException("The other device changed meanwhile. Try again.");
            }

            version = written.Version;
        }

        await SaveAsync(new SyncState { Code = key.Code, Version = version, Synced = RestorePoints.Compress(synced), LastSync = now });
        _log?.Info("sync", keepTheirs ? "Linked, data taken from the other device" : "Linked, data sent to the other device");
    }

    /// <summary>Forgets the link on this device; the other devices stay linked together.</summary>
    public async Task UnlinkAsync()
    {
        _pending?.Cancel();
        _state = null;
        Error = null;
        NeedsUpdate = false;
        await _storage.RemoveAsync(StateKey);
        _log?.Info("sync", "Unlinked");
        Changed?.Invoke();
    }

    /// <summary>Brings this device and the mailbox to the same data. Errors are kept in <see cref="Error"/>.</summary>
    public async Task SyncAsync(CancellationToken cancellationToken = default)
    {
        await LoadAsync();
        if (_state is null || !_tracker.IsLoaded)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken);
        IsSyncing = true;
        Changed?.Invoke();
        try
        {
            await SyncOnceAsync(cancellationToken);
            Error = null;
        }
        catch (SyncException ex)
        {
            Error = ex.Message;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            Error = "Can't reach the sync server. It syncs again once online.";
            _log?.Warn("sync", "Sync failed", ex);
        }
        finally
        {
            IsSyncing = false;
            _gate.Release();
            Changed?.Invoke();
        }
    }

    private async Task SyncOnceAsync(CancellationToken cancellationToken)
    {
        // A few rounds at most: each lost race against another device means its newer data must be merged first.
        for (var round = 0; round < 4 && _state is { } state; round++)
        {
            var key = SyncKey.Parse(state.Code) ?? throw new SyncException("The link code is damaged. Unlink and link again.");
            var export = _tracker.Export();
            var synced = state.Synced is null ? null : UnknownFields.Read(RestorePoints.Decompress(state.Synced));
            var read = await _relay.ReadAsync(key, state.Version, cancellationToken);
            NeedsUpdate = false;

            long version;
            string result;
            if (read.Status == RelayStatus.Found)
            {
                var envelope = await OpenAsync(key, read.Data!);
                var remote = ReadData(envelope);

                // The fields this app doesn't know stay as last synced (or as the other device has them): untouched here.
                var local = UnknownFields.Keep(export, synced, remote);
                var localChanged = !JsonNode.DeepEquals(local, synced);
                var merged = (JsonObject)DataMerge.Merge(
                    synced,
                    local,
                    remote,
                    localIsNewer: localChanged && (state.LocalChangedAt ?? DateTime.MinValue) > envelope.ChangedAt)!;
                var mergedJson = merged.ToJsonString();
                if (TrackerJson.Serialize(TrackerJson.Deserialize(mergedJson)) != export)
                {
                    await ApplyAsync(mergedJson);
                }

                // As the app holds it (e.g. the to-do day rolled over), with the fields it doesn't know.
                var resultNode = UnknownFields.Keep(_tracker.Export(), merged);
                result = resultNode.ToJsonString();
                if (JsonNode.DeepEquals(resultNode, remote))
                {
                    version = read.Version;
                }
                else
                {
                    var changedAt = localChanged ? state.LocalChangedAt ?? Now : envelope.ChangedAt;
                    var written = await _relay.WriteAsync(key, read.Version, await SealAsync(key, result, changedAt), cancellationToken);
                    if (!written.Written)
                    {
                        state.Version = read.Version;
                        state.Synced = RestorePoints.Compress(result);
                        continue;
                    }

                    version = written.Version;
                }
            }
            else
            {
                // Nothing new there (or an emptied mailbox): send this device's changes, if any.
                var local = UnknownFields.Keep(export, synced);
                result = local.ToJsonString();
                var baseVersion = read.Status == RelayStatus.Empty ? 0 : state.Version;
                if (JsonNode.DeepEquals(local, synced) && read.Status == RelayStatus.NotModified)
                {
                    version = state.Version;
                }
                else
                {
                    var written = await _relay.WriteAsync(key, baseVersion, await SealAsync(key, result, state.LocalChangedAt ?? Now), cancellationToken);
                    if (!written.Written)
                    {
                        continue;
                    }

                    version = written.Version;
                }
            }

            state.Version = version;
            state.Synced = RestorePoints.Compress(result);
            state.LastSync = Now;
            await SaveAsync(state);
            return;
        }
    }

    private DateTime Now => _time.GetLocalNow().DateTime;

    private async Task<string> SealAsync(SyncKey key, string json, DateTime changedAt) =>
        await _cipher.EncryptAsync(key, SyncEnvelope.Of(json, AppInfo.Version, changedAt).Serialize());

    private async Task<SyncEnvelope> OpenAsync(SyncKey key, string data) =>
        SyncEnvelope.Parse(await _cipher.DecryptAsync(key, data))
        ?? throw new SyncException("The data on the sync server can't be read with this code.");

    /// <summary>The other device's data, with the fields this app doesn't know kept as they are.</summary>
    private JsonObject ReadData(SyncEnvelope envelope)
    {
        try
        {
            return UnknownFields.Read(envelope.Json);
        }
        catch (FormatException) when (envelope.IsNewerThan(AppInfo.Version))
        {
            // Only a new data format stops the sync: new fields alone are kept and passed on.
            NeedsUpdate = true;
            throw new SyncException("The other device has a newer version of the app. Update this one to sync.");
        }
        catch (FormatException)
        {
            throw new SyncException("The data on the sync server can't be read.");
        }
    }

    private async Task ApplyAsync(string json)
    {
        _applying = true;
        try
        {
            await _history.ApplySyncAsync(json);
        }
        finally
        {
            _applying = false;
        }
    }

    private async Task SaveAsync(SyncState state)
    {
        _state = state;
        await _storage.SetAsync(StateKey, JsonSerializer.Serialize(state, TrackerJson.Options));
        Changed?.Invoke();
    }

    private async Task KeepStateAsync(SyncState state)
    {
        try
        {
            await _storage.SetAsync(StateKey, JsonSerializer.Serialize(state, TrackerJson.Options));
        }
        catch (Exception ex)
        {
            _log?.Warn("sync", "The sync state could not be saved", ex);
        }
    }

    private void OnTrackerChanged()
    {
        if (_applying || _state is null)
        {
            return;
        }

        _state.LocalChangedAt = Now;
        _ = KeepStateAsync(_state); // so a change made just before the app closes still counts as the newer one
        _pending?.Cancel();
        _pending = new CancellationTokenSource();
        _ = SendSoonAsync(_pending.Token);
    }

    private async Task SendSoonAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(SendDelay, _time, cancellationToken);
            await SyncAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // a newer change sends it
        }
        catch (Exception ex)
        {
            _log?.Warn("sync", "Sync after a change failed", ex);
        }
    }

    public void Dispose()
    {
        _tracker.Changed -= OnTrackerChanged;
        _pending?.Cancel();
    }

    private sealed class SyncState
    {
        public string Code { get; set; } = "";

        public long Version { get; set; }

        /// <summary>The data as last synced, compressed: the common copy merges start from.</summary>
        public string? Synced { get; set; }

        public DateTime? LocalChangedAt { get; set; }

        public DateTime? LastSync { get; set; }
    }
}

/// <summary>A sync problem to tell the user.</summary>
public sealed class SyncException(string message) : Exception(message);
