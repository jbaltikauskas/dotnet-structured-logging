namespace OrderFlow.Tests.TestSupport;

/// <summary>
/// Inner provider for decorator tests: records each call together with the scopes that were active
/// on the shared external scope provider at the moment <c>Log</c> ran.
/// </summary>
public sealed class RecordingLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public List<RecordedLog> Records { get; } = [];

    public bool IsDisposed { get; private set; }

    public bool ScopeProviderWasSet { get; private set; }

    public Func<LogLevel, bool> IsEnabledPredicate { get; init; } = static _ => true;

    public ILogger CreateLogger(string categoryName) => new RecordingLogger(categoryName, this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider)
    {
        _scopes = scopeProvider;
        ScopeProviderWasSet = true;
    }

    public void Dispose() => IsDisposed = true;

    public sealed record RecordedLog(
        string Category,
        LogLevel Level,
        EventId EventId,
        string Message,
        IReadOnlyList<object?> Scopes);

    private sealed class RecordingLogger(string category, RecordingLoggerProvider owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => owner._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => owner.IsEnabledPredicate(logLevel);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            List<object?> scopes = [];
            owner._scopes.ForEachScope(static (scope, list) => list.Add(scope), scopes);
            owner.Records.Add(new RecordedLog(category, logLevel, eventId, formatter(state, exception), scopes));
        }
    }
}
