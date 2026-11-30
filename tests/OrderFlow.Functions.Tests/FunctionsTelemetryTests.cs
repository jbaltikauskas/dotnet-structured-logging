using Azure.Monitor.OpenTelemetry.Exporter;

namespace OrderFlow.Functions.Tests;

public sealed class FunctionsTelemetryTests
{
    [Test]
    public async Task ConfigureAzureMonitor_TurnsOffTraceBasedLogSampling()
    {
        // Arrange: the exporter's own default would drop logs from unsampled traces
        AzureMonitorExporterOptions options = new() { EnableTraceBasedLogsSampler = true };

        // Act
        FunctionsTelemetry.ConfigureAzureMonitor(options);

        // Assert
        await Assert.That(options.EnableTraceBasedLogsSampler).IsFalse();
    }

    [Test]
    public async Task ConfigureLogging_IncludesScopesAndFormattedMessages()
    {
        // Arrange
        OpenTelemetryLoggerOptions options = new();

        // Act
        FunctionsTelemetry.ConfigureLogging(options);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(options.IncludeScopes).IsTrue();
            await Assert.That(options.IncludeFormattedMessage).IsTrue();
        }
    }

    [Test]
    public async Task ConfigureLogging_ExportsTheRenderedMessage_NotTheTemplate()
    {
        // Arrange
        CapturingLogExporter exporter = new();
        using (ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddOpenTelemetry(otel =>
               {
                   FunctionsTelemetry.ConfigureLogging(otel);
                   otel.AddProcessor(new SimpleLogRecordExportProcessor(exporter));
               })))
        {
            // Act
            factory.CreateLogger("OrderFlow.Functions.Test").OrderRejected("ORD-1", "basket is empty");
        }

        // Assert
        CapturingLogExporter.ExportedLog log = await Assert.That(exporter.Exported).HasSingleItem();
        await Assert.That(log.FormattedMessage).IsEqualTo("Order ORD-1 rejected: basket is empty");
    }

    [Test]
    public async Task Configure_RejectsNullOptions()
    {
        using (Assert.Multiple())
        {
            await Assert.That(() => FunctionsTelemetry.ConfigureLogging(null!)).Throws<ArgumentNullException>();
            await Assert.That(() => FunctionsTelemetry.ConfigureAzureMonitor(null!)).Throws<ArgumentNullException>();
        }
    }
}
