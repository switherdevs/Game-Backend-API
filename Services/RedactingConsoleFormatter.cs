using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace GameApi.Services;

/// <summary>
/// Formatter console tập trung che token cho mọi dòng log trước khi ghi ra stdout/stderr.
/// </summary>
public sealed class RedactingConsoleFormatter : ConsoleFormatter
{
    public const string FormatterName = "redacting-simple";

    private readonly ConsoleFormatterOptions _options;

    public RedactingConsoleFormatter(IOptionsMonitor<ConsoleFormatterOptions> options)
        : base(FormatterName)
    {
        _options = options?.CurrentValue ?? new ConsoleFormatterOptions();
    }

    public override void Write<TState>(
        in LogEntry<TState> logEntry,
        IExternalScopeProvider? scopeProvider,
        TextWriter textWriter)
    {
        ArgumentNullException.ThrowIfNull(textWriter);

        var message = logEntry.Formatter?.Invoke(logEntry.State, logEntry.Exception) ?? string.Empty;

        var timestamp = _options.UseUtcTimestamp ? DateTimeOffset.UtcNow : DateTimeOffset.Now;

        textWriter.Write(timestamp.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz"));
        textWriter.Write(' ');
        textWriter.Write(LevelLabel(logEntry.LogLevel));
        textWriter.Write(' ');
        textWriter.Write(logEntry.Category);
        textWriter.Write(": ");
        textWriter.Write(TokenRedactor.Redact(message));

        if (logEntry.Exception is not null)
        {
            textWriter.Write(Environment.NewLine);
            textWriter.Write(TokenRedactor.Redact(logEntry.Exception.ToString()));
        }

        textWriter.Write(Environment.NewLine);
        textWriter.Flush();
    }

    private static string LevelLabel(LogLevel level) => level switch
    {
        LogLevel.Trace => "trce",
        LogLevel.Debug => "dbug",
        LogLevel.Information => "info",
        LogLevel.Warning => "warn",
        LogLevel.Error => "fail",
        LogLevel.Critical => "crit",
        _ => "none"
    };
}