namespace OrderFlow.Diagnostics;

/// <summary>
/// Minimal <see cref="ILoggerProvider"/> that feeds every record into <see cref="LogEventAuditSink"/>.
/// Registered alongside the console provider, so the run can report on its own event ids.
/// </summary>
/// <remarks>
/// The provider alias lets the level for this provider be configured independently, for example
/// <c>"EventIdAudit": { "LogLevel": { "Default": "Trace" } }</c> in <c>appsettings.json</c>.
/// </remarks>
[ProviderAlias("EventIdAudit")]
public sealed class LogEventAuditProvider(LogEventAuditSink sink) : ILoggerProvider
{
    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new AuditingLogger(categoryName, sink);

    /// <inheritdoc />
    public void Dispose()
    {
    }

    private sealed class AuditingLogger(string category, LogEventAuditSink sink) : ILogger
    {
        public IDisposable BeginScope<TState>(TState state)
            where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => logLevel is not LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => sink.Record(category, logLevel, eventId);
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();

        private NullScope()
        {
        }

        public void Dispose()
        {
        }
    }
}
