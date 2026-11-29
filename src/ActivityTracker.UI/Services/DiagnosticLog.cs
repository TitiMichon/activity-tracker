using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;

namespace ActivityTracker.UI.Services;

/// <summary>
/// A small local log of what happens behind the scenes (update checks, installs, backups, reminders, errors), sent by
/// the user from Settings → Diagnostics to help find a problem (#88). It never holds what the user entered.
/// Writing never throws and never waits for the user: a failed write is dropped.
/// </summary>
public interface IDiagnosticLog
{
    /// <summary>Raised after an entry was added or the log was cleared.</summary>
    event Action? Changed;

    /// <summary>Adds an entry; with an exception, its type and messages (and stack for errors) are appended.</summary>
    Task WriteAsync(DiagnosticLevel level, string area, string message, Exception? exception = null);

    /// <summary>The whole log, oldest entry first; null when empty.</summary>
    Task<string?> ReadAsync();

    Task ClearAsync();
}

public static class DiagnosticLogExtensions
{
    /// <summary>Fire and forget: for places that cannot wait (catch blocks, event handlers).</summary>
    public static void Info(this IDiagnosticLog log, string area, string message) =>
        _ = log.WriteAsync(DiagnosticLevel.Info, area, message);

    public static void Warn(this IDiagnosticLog log, string area, string message, Exception? exception = null) =>
        _ = log.WriteAsync(DiagnosticLevel.Warning, area, message, exception);

    public static void Error(this IDiagnosticLog log, string area, string message, Exception? exception = null) =>
        _ = log.WriteAsync(DiagnosticLevel.Error, area, message, exception);

    public static async Task<int> CountAsync(this IDiagnosticLog log) => DiagnosticLogFormat.Count(await log.ReadAsync());
}

/// <summary>The log in the platform's key-value storage, under its own key (not in the data, the backups or the exports).</summary>
public sealed class DiagnosticLog(IKeyValueStorage storage, TimeProvider time) : IDiagnosticLog
{
    public const string StorageKey = "activity-tracker:diagnostic-log";

    /// <summary>A log that keeps nothing (services created without one).</summary>
    public static IDiagnosticLog None { get; } = new NoDiagnosticLog();

    // Set while this log writes, so an error raised by the storage itself is not logged again (and again).
    private static readonly AsyncLocal<bool> Writing = new();

    private readonly SemaphoreSlim _gate = new(1, 1);

    public event Action? Changed;

    /// <summary>True while a write is in progress on this flow (see <see cref="DiagnosticLoggerProvider"/>).</summary>
    public static bool IsWriting => Writing.Value;

    public async Task WriteAsync(DiagnosticLevel level, string area, string message, Exception? exception = null)
    {
        if (Writing.Value)
        {
            return;
        }

        if (exception is not null)
        {
            var details = level == DiagnosticLevel.Error ? DiagnosticLogFormat.DescribeWithStack(exception) : DiagnosticLogFormat.Describe(exception);
            message = message.Length > 0 ? $"{message}: {details}" : details;
        }

        var entry = DiagnosticLogFormat.Entry(time.GetUtcNow(), level, area, message);
        Writing.Value = true;
        try
        {
            await _gate.WaitAsync();
            try
            {
                // Read again every time: the Android alarms write to the same file while the app is open.
                var log = await storage.GetAsync(StorageKey);
                await storage.SetAsync(StorageKey, DiagnosticLogFormat.Append(log, entry));
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Diagnostic log write failed: {ex.Message}");
            return;
        }
        finally
        {
            Writing.Value = false;
        }

        Changed?.Invoke();
    }

    public async Task<string?> ReadAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var log = await storage.GetAsync(StorageKey);
            return string.IsNullOrEmpty(log) ? null : log;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await storage.RemoveAsync(StorageKey);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
    }

    private sealed class NoDiagnosticLog : IDiagnosticLog
    {
        public event Action? Changed { add { } remove { } }

        public Task WriteAsync(DiagnosticLevel level, string area, string message, Exception? exception = null) => Task.CompletedTask;

        public Task<string?> ReadAsync() => Task.FromResult<string?>(null);

        public Task ClearAsync() => Task.CompletedTask;
    }
}
