using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;
using Sidekick.Common.Crashes;

namespace Sidekick.Modules.Logs;

public class LogSink : ILogEventSink
{
    public static LogSink Instance { get; } = new();

    private LogSink() { }

    private readonly ITextFormatter textFormatter = new MessageTemplateTextFormatter("{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}");

    public CappedQueue<string> Entries = new(1000);

    public void Emit(LogEvent logEvent)
    {
        _ = logEvent ?? throw new ArgumentNullException(nameof(logEvent));
        using var writer = new StringWriter();
        textFormatter.Format(logEvent, writer);

        var logMessage = writer.ToString();
        Entries.Enqueue(logMessage);
        LogEventEmitted?.Invoke(logEvent.Level, logMessage);

        // ASP.NET only tells the log that it gave up on a page.
        if (logEvent is { Level: >= LogEventLevel.Error, Exception: { } exception } && logEvent.MessageTemplate.Text.StartsWith("Unhandled exception in circuit", StringComparison.Ordinal))
        {
            CrashLog.Write("A page crashed", exception);
        }
    }

    public event Action<LogEventLevel, string>? LogEventEmitted;
}
