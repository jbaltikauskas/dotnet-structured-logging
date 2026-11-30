using Microsoft.Extensions.DependencyInjection;

namespace OrderFlow.Functions.Tests;

public sealed class ProcessExceptionLoggingTests
{
    // Long enough that a record only reaches the exporter early if something forces a flush.
    private const int BatchDelayMs = 60_000;

    private static readonly BuildInfo Build = new("7.0.0.0", "7.0.0.42", "Development", "2026-11-27 10:00:00");
    private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(5);

    [Test]
    public async Task UnhandledException_Terminating_IsFlushedBeforeTheProcessWouldDie()
    {
        // Arrange
        using var pipeline = Pipeline.Create();
        InvalidOperationException crash = new("worker blew up");

        // Act
        ProcessExceptionLogging.OnUnhandledException(pipeline.Logger, pipeline.Provider, FlushTimeout, crash, isTerminating: true);

        // Assert: exported while the pipeline is still alive, so only the flush can have sent it
        CapturingLogExporter.ExportedLog log = await Assert.That(pipeline.Exporter.Exported).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(log.Level).IsEqualTo(LogLevel.Critical);
            await Assert.That(log.EventId).IsEqualTo(FunctionsLogEvents.UnhandledExceptionObserved);
            await Assert.That(log.Attributes["Source"]).IsEqualTo(ProcessExceptionLogging.AppDomainSource);
            await Assert.That(log.Attributes["IsTerminating"] is true).IsTrue();
            await Assert.That(log.Attributes["AssemblyVersion"]).IsEqualTo("7.0.0.0");
        }
    }

    [Test]
    public async Task UnhandledException_NotTerminating_IsLoggedWithoutForcingAFlush()
    {
        // Arrange
        CapturingLogExporter exporter;
        using (var pipeline = Pipeline.Create())
        {
            exporter = pipeline.Exporter;

            // Act
            ProcessExceptionLogging.OnUnhandledException(
                pipeline.Logger, pipeline.Provider, FlushTimeout, new InvalidOperationException("x"), isTerminating: false);

            // Assert: still sitting in the batch
            await Assert.That(exporter.Exported).IsEmpty();
        }

        // Leaving the block disposes the pipeline, which drains the batch
        await Assert.That(exporter.Exported).HasSingleItem();
    }

    [Test]
    public async Task UnhandledException_WithANonExceptionPayload_IsWrapped()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        ProcessExceptionLogging.OnUnhandledException(logger, null, FlushTimeout, "plain string thrown by native code", isTerminating: true);

        // Assert
        Exception? logged = logger.LatestRecord.Exception;
        using (Assert.Multiple())
        {
            await Assert.That(logged).IsTypeOf<InvalidOperationException>();
            await Assert.That(logged!.Message).Contains("plain string thrown by native code");
        }
    }

    [Test]
    public async Task UnhandledException_WithoutAProvider_StillLogsAndDoesNotThrow()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        ProcessExceptionLogging.OnUnhandledException(logger, null, FlushTimeout, new InvalidOperationException("x"), isTerminating: true);

        // Assert
        await Assert.That(logger.LatestRecord.Id.Id).IsEqualTo(FunctionsLogEvents.UnhandledExceptionObserved);
    }

    [Test]
    public async Task UnhandledException_DuringShutdown_AfterTheProviderIsDisposed_DoesNotThrow()
    {
        // Arrange: a crash that arrives after the host has already torn logging down
        var pipeline = Pipeline.Create();
        pipeline.Dispose();

        // Act / Assert
        await Assert.That(() => ProcessExceptionLogging.OnUnhandledException(
                pipeline.Logger, pipeline.Provider, FlushTimeout, new InvalidOperationException("x"), isTerminating: true))
            .ThrowsNothing();
    }

    [Test]
    public async Task UnobservedTaskException_IsLoggedAtErrorAndMarkedObserved()
    {
        // Arrange
        FakeLogger logger = new();
        AggregateException faults = new(new TimeoutException("fire-and-forget call timed out"));
        UnobservedTaskExceptionEventArgs args = new(faults);

        // Act
        ProcessExceptionLogging.OnUnobservedTaskException(logger, args);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(logger.LatestRecord.Level).IsEqualTo(LogLevel.Error);
            await Assert.That(logger.LatestRecord.Id.Id).IsEqualTo(FunctionsLogEvents.UnobservedTaskException);
            await Assert.That(logger.LatestRecord.Exception).IsSameReferenceAs(faults);
            await Assert.That(args.Observed).IsTrue();
        }
    }

    [Test]
    public async Task Register_ThenDispose_CanBeRepeatedAndDisposedTwice()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        IDisposable first = ProcessExceptionLogging.Register(logger, null, FlushTimeout);
        IDisposable second = ProcessExceptionLogging.Register(logger, null, FlushTimeout);

        // Assert
        await Assert.That(() =>
        {
            first.Dispose();
            second.Dispose();
            first.Dispose();
        }).ThrowsNothing();
    }

    [Test]
    public async Task StartupFailure_WithoutALogger_WritesEventBuildAndExceptionToStderr()
    {
        // Arrange: the host was never built, so there is no telemetry pipeline
        await using StringWriter stderr = new();
        InvalidOperationException failure = new("options validation failed");

        // Act
        ProcessExceptionLogging.ReportStartupFailure(failure, Build, stderr, logger: null, loggerProvider: null, FlushTimeout);

        // Assert
        string line = stderr.ToString();
        using (Assert.Multiple())
        {
            await Assert.That(line).Contains($"WorkerStartupFailed {FunctionsLogEvents.WorkerStartupFailed}");
            await Assert.That(line).Contains("AssemblyVersion=7.0.0.0");
            await Assert.That(line).Contains("FileVersion=7.0.0.42");
            await Assert.That(line).Contains("System.InvalidOperationException: options validation failed");
        }
    }

    [Test]
    public async Task StartupFailure_WithAPipeline_IsLoggedAtCriticalAndFlushed()
    {
        // Arrange
        using var pipeline = Pipeline.Create();
        await using StringWriter stderr = new();

        // Act
        ProcessExceptionLogging.ReportStartupFailure(
            new InvalidOperationException("gRPC channel refused"), Build, stderr, pipeline.Logger, pipeline.Provider, FlushTimeout);

        // Assert: exported while the pipeline is still alive, so the flush sent it; stderr still written
        CapturingLogExporter.ExportedLog log = await Assert.That(pipeline.Exporter.Exported).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(log.Level).IsEqualTo(LogLevel.Critical);
            await Assert.That(log.EventId).IsEqualTo(FunctionsLogEvents.WorkerStartupFailed);
            await Assert.That(log.Attributes["AssemblyVersion"]).IsEqualTo("7.0.0.0");
            await Assert.That(stderr.ToString()).Contains("gRPC channel refused");
        }
    }

    [Test]
    public async Task StartupFailure_RejectsNullArguments()
    {
        // TextWriter.Null needs no disposal, and static lambdas capture nothing from this scope.
        using (Assert.Multiple())
        {
            await Assert.That(static () => ProcessExceptionLogging.ReportStartupFailure(
                    null!, Build, TextWriter.Null, null, null, FlushTimeout))
                .Throws<ArgumentNullException>();
            await Assert.That(static () => ProcessExceptionLogging.ReportStartupFailure(
                    new InvalidOperationException(), null!, TextWriter.Null, null, null, FlushTimeout))
                .Throws<ArgumentNullException>();
            await Assert.That(static () => ProcessExceptionLogging.ReportStartupFailure(
                    new InvalidOperationException(), Build, null!, null, null, FlushTimeout))
                .Throws<ArgumentNullException>();
        }
    }

    [Test]
    public async Task Handlers_RejectNullArguments()
    {
        FakeLogger logger = new();

        using (Assert.Multiple())
        {
            await Assert.That(() => ProcessExceptionLogging.Register(null!, null, FlushTimeout)).Throws<ArgumentNullException>();
            await Assert.That(() => ProcessExceptionLogging.OnUnhandledException(null!, null, FlushTimeout, new InvalidOperationException(), true))
                .Throws<ArgumentNullException>();
            await Assert.That(() => ProcessExceptionLogging.OnUnobservedTaskException(null!, new(new AggregateException())))
                .Throws<ArgumentNullException>();
            await Assert.That(() => ProcessExceptionLogging.OnUnobservedTaskException(logger, null!))
                .Throws<ArgumentNullException>();
        }
    }

    /// <summary>The same shape as the Functions worker: OpenTelemetry logging from DI, batched export.</summary>
    private sealed class Pipeline : IDisposable
    {
        private readonly ServiceProvider _services;

        private Pipeline(ServiceProvider services, CapturingLogExporter exporter)
        {
            _services = services;
            Exporter = exporter;
            Provider = services.GetRequiredService<LoggerProvider>();
            Logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("OrderFlow.Functions.Process");
        }

        public CapturingLogExporter Exporter { get; }

        public LoggerProvider Provider { get; }

        public ILogger Logger { get; }

        public static Pipeline Create()
        {
            CapturingLogExporter exporter = new();

            ServiceCollection services = new();
            services.AddLogging(builder => builder.AddOpenTelemetry());
            services.AddOpenTelemetry().WithLogging(logging => logging
                .AddProcessor(new BuildInfoLogProcessor(Build))
                .AddProcessor(new BatchLogRecordExportProcessor(exporter, scheduledDelayMilliseconds: BatchDelayMs)));

            return new Pipeline(services.BuildServiceProvider(), exporter);
        }

        public void Dispose() => _services.Dispose();
    }
}
