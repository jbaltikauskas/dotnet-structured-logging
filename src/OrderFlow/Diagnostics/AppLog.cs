namespace OrderFlow.Diagnostics;

/// <summary>
/// Host and application lifecycle logs.
/// </summary>
/// <remarks>
/// Demonstrates the <c>static partial</c> + <c>this ILogger</c> shape: the generated method becomes
/// an extension method, so call sites read <c>logger.AppStarting(...)</c>.
/// </remarks>
public static partial class AppLog
{
    [LoggerMessage(
        EventId = LogEvents.Lifecycle.AppStarting,
        EventName = nameof(AppStarting),
        Level = LogLevel.Information,
        Message = "OrderFlow {Version} starting on {Runtime} / {Os} (pid {ProcessId}, env {Environment})")]
    public static partial void AppStarting(
        this ILogger logger,
        string version,
        string runtime,
        string os,
        int processId,
        string environment);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.ConfigurationResolved,
        EventName = nameof(ConfigurationResolved),
        Level = LogLevel.Debug,
        Message = "Configuration resolved: batchSize={BatchSize}, formatter={Formatter}, highValueThreshold={HighValueThreshold:F2}, maxPaymentAttempts={MaxPaymentAttempts}, seed={Seed}")]
    public static partial void ConfigurationResolved(
        this ILogger logger,
        int batchSize,
        string formatter,
        decimal highValueThreshold,
        int maxPaymentAttempts,
        int seed);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.LoggingPipelineConfigured,
        EventName = nameof(LoggingPipelineConfigured),
        Level = LogLevel.Debug,
        Message = "Logging pipeline configured: providers=[{Providers}], minimumLevel={MinimumLevel}, scopes={ScopesEnabled}, activityTracking={ActivityTracking}, registeredEventIds={RegisteredEventIds}")]
    public static partial void LoggingPipelineConfigured(
        this ILogger logger,
        string providers,
        string minimumLevel,
        bool scopesEnabled,
        string activityTracking,
        int registeredEventIds);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.ApplicationReady,
        EventName = nameof(ApplicationReady),
        Level = LogLevel.Information,
        Message = "Application ready after {StartupMs} ms")]
    public static partial void ApplicationReady(this ILogger logger, long startupMs);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.BatchStarting,
        EventName = nameof(BatchStarting),
        Level = LogLevel.Information,
        Message = "Processing batch {BatchId} with {OrderCount} orders")]
    public static partial void BatchStarting(this ILogger logger, string batchId, int orderCount);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.BatchCompleted,
        EventName = nameof(BatchCompleted),
        Level = LogLevel.Information,
        Message = "Batch {BatchId} completed in {ElapsedMs} ms: {Completed} completed, {Rejected} rejected, {Backordered} backordered, {Declined} declined, {Failed} failed")]
    public static partial void BatchCompleted(
        this ILogger logger,
        string batchId,
        long elapsedMs,
        int completed,
        int rejected,
        int backordered,
        int declined,
        int failed);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.ApplicationStopping,
        EventName = nameof(ApplicationStopping),
        Level = LogLevel.Information,
        Message = "Application stopping (reason {Reason})")]
    public static partial void ApplicationStopping(this ILogger logger, string reason);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.ApplicationStopped,
        EventName = nameof(ApplicationStopped),
        Level = LogLevel.Information,
        Message = "Application stopped with exit code {ExitCode} after {UptimeMs} ms")]
    public static partial void ApplicationStopped(this ILogger logger, int exitCode, long uptimeMs);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.ShutdownSignalReceived,
        EventName = nameof(ShutdownSignalReceived),
        Level = LogLevel.Warning,
        Message = "Shutdown signal {Signal} received; cancelling in-flight work")]
    public static partial void ShutdownSignalReceived(this ILogger logger, string signal);

    /// <summary>
    /// The <see cref="Exception"/> parameter is handled implicitly by the generator, so the message
    /// template deliberately contains no placeholder for it (adding one would raise SYSLIB1013).
    /// </summary>
    [LoggerMessage(
        EventId = LogEvents.Lifecycle.UnhandledExceptionObserved,
        EventName = nameof(UnhandledExceptionObserved),
        Level = LogLevel.Critical,
        Message = "Unhandled exception observed in {Source}; terminating={IsTerminating}")]
    public static partial void UnhandledExceptionObserved(
        this ILogger logger,
        Exception exception,
        string source,
        bool isTerminating);

    [LoggerMessage(
        EventId = LogEvents.Lifecycle.UnobservedTaskException,
        EventName = nameof(UnobservedTaskException),
        Level = LogLevel.Error,
        Message = "Unobserved task exception was retrieved and marked observed")]
    public static partial void UnobservedTaskException(this ILogger logger, Exception exception);
}
