using ActivityTracker.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ActivityTracker.UI.Services;

/// <summary>
/// Writes the errors logged by the framework (e.g. an exception thrown while rendering a page) to the diagnostic log.
/// The log is resolved on first use, so creating the logger factory never builds the storage.
/// </summary>
public sealed class DiagnosticLoggerProvider(IServiceProvider services) : ILoggerProvider
{
    private IDiagnosticLog? _log;

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void Dispose()
    {
    }

    private IDiagnosticLog? Log => _log ??= services.GetService<IDiagnosticLog>();

    private sealed class Logger(DiagnosticLoggerProvider provider, string category) : ILogger
    {
        // The error boundary of the layout writes its errors itself.
        private readonly bool _ignored = category.Contains("ErrorBoundary", StringComparison.Ordinal);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error && !_ignored;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel) || DiagnosticLog.IsWriting)
            {
                return;
            }

            try
            {
                var area = category[(category.LastIndexOf('.') + 1)..];
                var message = formatter(state, exception).Split('\n')[0].Trim();
                if (exception is not null && message.Contains(exception.Message, StringComparison.Ordinal))
                {
                    message = ""; // the exception's own description follows
                }

                _ = provider.Log?.WriteAsync(DiagnosticLevel.Error, area, message, exception);
            }
            catch (Exception)
            {
                // Logging must never break what was being logged.
            }
        }
    }
}

/// <summary>Writes crashes and forgotten task errors to the diagnostic log (set up once by each host).</summary>
public static class DiagnosticHooks
{
    private static bool _installed;

    public static void Install(IDiagnosticLog log)
    {
        if (_installed)
        {
            return;
        }

        _installed = true;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var write = log.WriteAsync(DiagnosticLevel.Error, "crash", e.IsTerminating ? "Unhandled exception, the app stops" : "Unhandled exception", e.ExceptionObject as Exception);
            if (!OperatingSystem.IsBrowser())
            {
                write.Wait(TimeSpan.FromSeconds(2)); // the process is about to end: give the entry a chance to reach the file
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
            _ = log.WriteAsync(DiagnosticLevel.Error, "task", "Unobserved task exception", e.Exception);
    }
}

/// <summary>Writes what a release host answered to the diagnostic log (one line per host and check).</summary>
public sealed class LoggedReleaseSource(IReleaseSource inner, string host, IDiagnosticLog log) : IReleaseSource
{
    public async Task<IReadOnlyList<AppRelease>> GetReleasesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var releases = await inner.GetReleasesAsync(cancellationToken);
            log.Info("update", $"{host}: {releases.Count} versions");
            return releases;
        }
        catch (Exception ex)
        {
            log.Warn("update", host, ex);
            throw;
        }
    }
}
