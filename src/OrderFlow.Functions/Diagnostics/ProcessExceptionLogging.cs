namespace OrderFlow.Functions.Diagnostics;

/// <summary>
/// Logs exceptions that escape every function invocation: <see cref="AppDomain.UnhandledException"/>
/// and <see cref="TaskScheduler.UnobservedTaskException"/>. Mirrors the console app's handlers in
/// <c>src/OrderFlow/Program.cs</c>, with one addition: OpenTelemetry exports logs in batches, so
/// when the process is about to die the handler forces a flush, or the crash record would be lost.
/// </summary>
public static class ProcessExceptionLogging
{
    /// <summary>
    /// Upper bound for the flush on a terminating crash. Kept short because the runtime gives an
    /// unhandled-exception handler only a few seconds before the process is torn down.
    /// </summary>
    public static readonly TimeSpan DefaultFlushTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Source name recorded for AppDomain-level exceptions.</summary>
    public const string AppDomainSource = "AppDomain";

    /// <summary>Subscribes both handlers; disposing the result unsubscribes them.</summary>
    public static IDisposable Register(ILogger logger, LoggerProvider? loggerProvider, TimeSpan flushTimeout)
    {
        ArgumentNullException.ThrowIfNull(logger);

        UnhandledExceptionEventHandler onUnhandled = (_, args) =>
            OnUnhandledException(logger, loggerProvider, flushTimeout, args.ExceptionObject, args.IsTerminating);
        EventHandler<UnobservedTaskExceptionEventArgs> onUnobserved = (_, args) =>
            OnUnobservedTaskException(logger, args);

        AppDomain.CurrentDomain.UnhandledException += onUnhandled;
        TaskScheduler.UnobservedTaskException += onUnobserved;

        return new Subscription(() =>
        {
            AppDomain.CurrentDomain.UnhandledException -= onUnhandled;
            TaskScheduler.UnobservedTaskException -= onUnobserved;
        });
    }

    /// <summary>Logs an AppDomain-level exception and, if the process is terminating, flushes logs.</summary>
    public static void OnUnhandledException(
        ILogger logger,
        LoggerProvider? loggerProvider,
        TimeSpan flushTimeout,
        object exceptionObject,
        bool isTerminating)
    {
        ArgumentNullException.ThrowIfNull(logger);

        Exception exception = exceptionObject as Exception
            ?? new InvalidOperationException($"Non-exception payload: {exceptionObject}");

        logger.UnhandledExceptionObserved(exception, AppDomainSource, isTerminating);

        if (isTerminating)
        {
            TryFlush(loggerProvider, flushTimeout);
        }
    }

    /// <summary>Logs an unobserved task exception and marks it observed.</summary>
    public static void OnUnobservedTaskException(ILogger logger, UnobservedTaskExceptionEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(args);

        logger.UnobservedTaskException(args.Exception);
        args.SetObserved();
    }

    /// <summary>
    /// Reports an exception thrown while building or starting the host. Always writes one line to
    /// <paramref name="stderr"/>, because the Functions host forwards worker stderr to its own telemetry
    /// and that is the only channel left when the worker's OpenTelemetry pipeline never started. When a
    /// logger exists (the host was built), the failure is also logged and flushed.
    /// </summary>
    public static void ReportStartupFailure(
        Exception exception,
        BuildInfo buildInfo,
        TextWriter stderr,
        ILogger? logger,
        LoggerProvider? loggerProvider,
        TimeSpan flushTimeout)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(buildInfo);
        ArgumentNullException.ThrowIfNull(stderr);

        string build = string.Join(' ', buildInfo.ToProperties().Select(static p => $"{p.Key}={p.Value}"));
        stderr.WriteLine($"[{nameof(FunctionsLog.WorkerStartupFailed)} {FunctionsLogEvents.WorkerStartupFailed}] {build} {exception}");
        stderr.Flush();

        if (logger is null)
        {
            return;
        }

        logger.WorkerStartupFailed(exception);
        TryFlush(loggerProvider, flushTimeout);
    }

    private static void TryFlush(LoggerProvider? loggerProvider, TimeSpan flushTimeout)
    {
        if (loggerProvider is null)
        {
            return;
        }

        try
        {
            loggerProvider.ForceFlush((int)flushTimeout.TotalMilliseconds);
        }
#pragma warning disable CA1031 // A throwing flush must not replace the crash that is being reported.
        catch (Exception)
#pragma warning restore CA1031
        {
            // Nothing else can be done: the logging pipeline itself is what failed.
        }
    }

    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        private Action? _unsubscribe = unsubscribe;

        public void Dispose() => Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();
    }
}
