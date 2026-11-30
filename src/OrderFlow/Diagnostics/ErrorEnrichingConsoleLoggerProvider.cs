namespace OrderFlow.Diagnostics;

/// <summary>
/// Decorates the console provider so every record at <see cref="MinimumLevel"/> or above is written
/// inside a <see cref="BuildInfo"/> scope. Lower levels are forwarded untouched.
/// </summary>
/// <remarks>
/// The <c>Console</c> alias keeps the <c>Logging:Console:LogLevel</c> rules applying, because the
/// logger factory selects filter rules by the registered provider's type and alias. The console
/// logger formats each record synchronously on the calling thread, so the scope pushed around the
/// inner <c>Log</c> call is captured before it is popped.
/// </remarks>
[ProviderAlias("Console")]
public sealed class ErrorEnrichingConsoleLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    /// <summary>Lowest level that receives the build scope.</summary>
    public const LogLevel MinimumLevel = LogLevel.Error;

    private readonly ILoggerProvider _inner;
    private readonly StructuredScope _buildScope;

    /// <summary>Wraps <paramref name="inner"/> and tags its Error+ records with <paramref name="buildInfo"/>.</summary>
    public ErrorEnrichingConsoleLoggerProvider(ILoggerProvider inner, BuildInfo buildInfo)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(buildInfo);

        _inner = inner;
        _buildScope = buildInfo.ToScope();
    }

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) =>
        new EnrichingLogger(_inner.CreateLogger(categoryName), _buildScope);

    /// <inheritdoc />
    public void SetScopeProvider(IExternalScopeProvider scopeProvider)
    {
        if (_inner is ISupportExternalScope supportsScopes)
        {
            supportsScopes.SetScopeProvider(scopeProvider);
        }
    }

    /// <inheritdoc />
    public void Dispose() => _inner.Dispose();

    private sealed class EnrichingLogger(ILogger inner, StructuredScope buildScope) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => inner.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel is < MinimumLevel or LogLevel.None)
            {
                inner.Log(logLevel, eventId, state, exception, formatter);
                return;
            }

            using IDisposable? scope = inner.BeginScope(buildScope);
            inner.Log(logLevel, eventId, state, exception, formatter);
        }
    }
}
