using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Crashes;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Ui.Utilities;

namespace Sidekick.Common.Ui.Errors;

/// <summary>
/// Captures errors thrown from its child content.
/// </summary>
public class LoggingErrorBoundary : ErrorBoundary
{
    [Inject]
    private ILogger<LoggingErrorBoundary> Logger { get; set; } = null!;

    [Inject]
    private SafeJsRuntime JsRuntime { get; set; } = null!;

    /// <summary>
    /// Gets when a page last failed to show, or null when none did since the start.
    /// </summary>
    public static DateTime? LastErrorAt { get; private set; }

    public Exception? CapturedException => CurrentException;

    protected override async Task OnErrorAsync(Exception exception)
    {
        LastErrorAt = DateTime.UtcNow;
        if (exception is AggregateException aggregateException && aggregateException.InnerException != null)
        {
            exception = aggregateException.InnerException;
        }

        // Those are messages for the player, like an item that can't be read.
        if (exception is not SidekickException)
        {
            CrashLog.Write("A page failed", exception);
        }

        await JsRuntime.InvokeVoidAsync("console.error", exception.ToString());
        Logger.LogError(exception, "[ErrorBoundary] An error occurred.");

        await base.OnErrorAsync(exception);

        // When two parts fail at once, the second one empties the page again. Drawing it once more brings the message back.
        await Task.Yield();
        await InvokeAsync(StateHasChanged);
    }
}
