using Azure.Monitor.OpenTelemetry.Exporter;

namespace OrderFlow.Functions.Diagnostics;

/// <summary>
/// OpenTelemetry option callbacks used by <c>Program.cs</c>. Kept here, not inline, so tests can check
/// the settings that decide whether error records reach Application Insights at all.
/// </summary>
public static class FunctionsTelemetry
{
    /// <summary>Worker <c>ILogger</c> → OpenTelemetry bridge settings.</summary>
    public static void ConfigureLogging(OpenTelemetryLoggerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Worker logs omit scopes unless asked; with this, OrderId and other scope values reach the exporter.
        options.IncludeScopes = true;

        // The Azure Monitor exporter fills the message column from Exception.Message, then FormattedMessage,
        // then the raw template. Without this, records without an exception show "Order {OrderId} ...".
        options.IncludeFormattedMessage = true;
    }

    /// <summary>Azure Monitor exporter settings.</summary>
    public static void ConfigureAzureMonitor(AzureMonitorExporterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Since exporter 1.6 traces are rate-limited to 5 per second by default, and trace-based log
        // sampling (on by default) drops every log record whose trace was not sampled. Each log written
        // inside a function invocation carries the worker's invocation span, so under load Error and
        // Critical records would be silently dropped. Traces stay sampled; logs are always kept.
        options.EnableTraceBasedLogsSampler = false;
    }
}
