using ActivityTracker.Core.Services;
using ActivityTracker.UI.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace ActivityTracker.UI.Components;

/// <summary>
/// Catches an error thrown by a page, so the rest of the app keeps working, and writes it to the diagnostic log (#88).
/// </summary>
public sealed class LoggedErrorBoundary : ErrorBoundary
{
    [Inject] private IDiagnosticLog Log { get; set; } = default!;

    protected override async Task OnErrorAsync(Exception exception)
    {
        await Log.WriteAsync(DiagnosticLevel.Error, "page", "Unhandled exception on a page", exception);
        await base.OnErrorAsync(exception);
    }
}
