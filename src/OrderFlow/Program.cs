long processStarted = Stopwatch.GetTimestamp();

// An activity listener has to exist before the first StartActivity call, otherwise the pipeline
// produces no activity and the TraceId/SpanId scopes stay empty.
using ActivityListener activityListener = Telemetry.RegisterListener();

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

// Friendly aliases on top of the default --Section:Key=value command line provider.
builder.Configuration.AddCommandLine(args, new Dictionary<string, string>
{
    ["--formatter"] = "OrderFlow:Formatter",
    ["--batch"] = "OrderFlow:BatchSize",
    ["--seed"] = "OrderFlow:Seed",
    // Targets the console provider's own rule for this app's categories: provider-specific rules in
    // appsettings.json override the general Logging:LogLevel section, so aliasing the general key
    // would silently do nothing.
    ["--level"] = "Logging:Console:LogLevel:OrderFlow",
    ["--delay"] = "OrderFlow:DelayBetweenOrdersMs",
});

IConfigurationSection orderFlowSection = builder.Configuration.GetSection(OrderFlowOptions.SectionName);
OrderFlowOptions bootstrapOptions = orderFlowSection.Get<OrderFlowOptions>() ?? new OrderFlowOptions();

bool useJsonConsole = string.Equals(bootstrapOptions.Formatter, "json", StringComparison.OrdinalIgnoreCase);
const ActivityTrackingOptions activityTracking =
    ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId | ActivityTrackingOptions.ParentId;

LogEventAuditSink auditSink = new();

builder.Logging.ClearProviders();

// Levels and per-category filters still come from the "Logging" section of appsettings.json.
builder.Logging.Configure(loggerOptions => loggerOptions.ActivityTrackingOptions = activityTracking);

if (useJsonConsole)
{
    builder.Logging.AddJsonConsole(console =>
    {
        console.IncludeScopes = true;
        console.UseUtcTimestamp = true;
        console.TimestampFormat = "O";
        console.JsonWriterOptions = new JsonWriterOptions { Indented = true };
    });
}
else
{
    builder.Logging.AddSimpleConsole(console =>
    {
        console.IncludeScopes = true;
        console.SingleLine = false;
        console.UseUtcTimestamp = true;
        console.TimestampFormat = "HH:mm:ss.fff ";
        console.ColorBehavior = LoggerColorBehavior.Enabled;
    });
}

// Tags every Error and Critical console record with the build that wrote it (AssemblyVersion,
// FileVersion, VSTSBuildType and VSTS.Build.Date scope), without the [LoggerMessage] methods having to carry version parameters.
builder.Logging.EnrichErrorsWithBuildInfo(BuildInfo.Current);

// Custom provider: counts every record by event id so the run can audit its own logging.
builder.Logging.AddProvider(new LogEventAuditProvider(auditSink));

builder.Services.AddOptions<OrderFlowOptions>()
    .Bind(orderFlowSection)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(auditSink);
builder.Services.AddSingleton<LogEventAuditReporter>();
builder.Services.AddSingleton<IJitterSource, JitterSource>();
builder.Services.AddSingleton<IOrderValidator, OrderValidator>();
builder.Services.AddSingleton<IInventoryService, InventoryService>();
builder.Services.AddSingleton<IPaymentGateway, PaymentGateway>();
builder.Services.AddSingleton<IShippingService, ShippingService>();
builder.Services.AddSingleton<OrderProcessor>();
builder.Services.AddHostedService<OrderFlowWorker>();

using IHost host = builder.Build();

ILoggerFactory loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
ILogger bootstrapLogger = loggerFactory.CreateLogger("OrderFlow.Bootstrap");

AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
{
    Exception exception = eventArgs.ExceptionObject as Exception
        ?? new InvalidOperationException($"Non-exception payload: {eventArgs.ExceptionObject}");

    bootstrapLogger.UnhandledExceptionObserved(exception, "AppDomain", eventArgs.IsTerminating);
};

TaskScheduler.UnobservedTaskException += (_, eventArgs) =>
{
    bootstrapLogger.UnobservedTaskException(eventArgs.Exception);
    eventArgs.SetObserved();
};

Console.CancelKeyPress += (_, eventArgs) =>
    bootstrapLogger.ShutdownSignalReceived(eventArgs.SpecialKey.ToString());

bootstrapLogger.AppStarting(
    version: BuildInfo.Current.AssemblyVersion,
    runtime: Environment.Version.ToString(),
    os: Environment.OSVersion.VersionString,
    processId: Environment.ProcessId,
    environment: builder.Environment.EnvironmentName);

bootstrapLogger.ConfigurationResolved(
    bootstrapOptions.BatchSize,
    useJsonConsole ? "json" : "simple",
    bootstrapOptions.HighValueThreshold,
    bootstrapOptions.MaxPaymentAttempts,
    bootstrapOptions.Seed);

bootstrapLogger.AuditSinkInitialized(LogEventCatalog.Count);

bootstrapLogger.LoggingPipelineConfigured(
    providers: useJsonConsole ? "JsonConsole+BuildInfo, EventIdAudit" : "SimpleConsole+BuildInfo, EventIdAudit",
    minimumLevel: builder.Configuration["Logging:LogLevel:Default"] ?? "Information",
    scopesEnabled: true,
    activityTracking: activityTracking.ToString(),
    registeredEventIds: LogEventCatalog.Count);

bootstrapLogger.EventIdCatalogVerified(
    LogEventCatalog.Count,
    LogEventCatalog.All.Select(static descriptor => descriptor.Subsystem).Distinct().Count(),
    string.Join(", ", LogEventCatalog.All
        .GroupBy(static descriptor => descriptor.EventId / 1000)
        .Select(static group => $"{group.Key}xxx:{group.Count()}")));

IHostApplicationLifetime lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();

lifetime.ApplicationStarted.Register(() =>
    bootstrapLogger.ApplicationReady((long)Stopwatch.GetElapsedTime(processStarted).TotalMilliseconds));

lifetime.ApplicationStopping.Register(() => bootstrapLogger.ApplicationStopping("batch-complete"));

// Deliberately not host.RunAsync(): that disposes the host in its finally block, which tears down
// the logging providers before the shutdown logs and the audit report below could be written.
await host.StartAsync().ConfigureAwait(false);
await host.WaitForShutdownAsync().ConfigureAwait(false);

bootstrapLogger.ApplicationStopped(
    exitCode: 0,
    uptimeMs: (long)Stopwatch.GetElapsedTime(processStarted).TotalMilliseconds);

// Reported after the host stops, so the lifecycle event ids are already counted.
if (bootstrapOptions.EmitAuditReport)
{
    host.Services.GetRequiredService<LogEventAuditReporter>().Report();
}

return 0;
