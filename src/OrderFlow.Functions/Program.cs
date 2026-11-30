using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Azure.Functions.Worker.OpenTelemetry;
using OpenTelemetry.Resources;

const string ServiceName = "orderflow-functions";
const string ConnectionStringSetting = "APPLICATIONINSIGHTS_CONNECTION_STRING";

IHost host;
try
{
    FunctionsApplicationBuilder builder = FunctionsApplication.CreateBuilder(args);

    // Scopes and formatted messages; see FunctionsTelemetry for why each one matters.
    builder.Logging.AddOpenTelemetry(FunctionsTelemetry.ConfigureLogging);

    IOpenTelemetryBuilder telemetry = builder.Services.AddOpenTelemetry()
        // service.version lands in application_Version on all of this worker's telemetry.
        .ConfigureResource(resource => resource.AddService(ServiceName, serviceVersion: BuildInfo.Current.AssemblyVersion))
        // Registered before any exporter: processors run in registration order.
        .WithLogging(logging => logging.AddProcessor(new BuildInfoLogProcessor(BuildInfo.Current)))
        .UseFunctionsWorkerDefaults();

    // The Azure Monitor exporter throws at startup without a connection string, so local runs
    // (func start without Application Insights) print to the console instead.
    if (string.IsNullOrWhiteSpace(builder.Configuration[ConnectionStringSetting]))
    {
        telemetry.WithLogging(logging => logging.AddConsoleExporter());
    }
    else
    {
        // Keeps trace-based log sampling from dropping error records; see FunctionsTelemetry.
        telemetry.UseAzureMonitorExporter(FunctionsTelemetry.ConfigureAzureMonitor);
    }

    host = builder.Build();
}
catch (Exception ex)
{
    // No telemetry pipeline exists yet: stderr is forwarded by the Functions host and is all that is left.
    ProcessExceptionLogging.ReportStartupFailure(
        ex, BuildInfo.Current, Console.Error, logger: null, loggerProvider: null, ProcessExceptionLogging.DefaultFlushTimeout);
    throw;
}

using (host)
{
    // Process-level safety net for exceptions that escape every invocation. OpenTelemetry exports logs in
    // batches, so on a terminating crash the handler flushes the provider; otherwise the one record that
    // explains the crash would die with the process.
    ILogger processLogger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("OrderFlow.Functions.Process");
    LoggerProvider? loggerProvider = host.Services.GetService<LoggerProvider>();
    using IDisposable processExceptions = ProcessExceptionLogging.Register(
        processLogger, loggerProvider, ProcessExceptionLogging.DefaultFlushTimeout);

    try
    {
        host.Run();
    }
    catch (Exception ex)
    {
        // Reported while the host (and its logging pipeline) is still alive, so the record can be flushed.
        ProcessExceptionLogging.ReportStartupFailure(
            ex, BuildInfo.Current, Console.Error, processLogger, loggerProvider, ProcessExceptionLogging.DefaultFlushTimeout);
        throw;
    }
}
