namespace OrderFlow.Functions.Tests;

public sealed class BuildInfoLogProcessorTests
{
    private const string Category = "OrderFlow.Functions.Test";

    private static readonly BuildInfo Build = new("4.5.6.0", "4.5.6.789", "Production", "2026-11-27 10:00:00");

    [Test]
    [Arguments(LogLevel.Error)]
    [Arguments(LogLevel.Critical)]
    public async Task ErrorAndAbove_ReachTheExporterWithBothVersions(LogLevel level)
    {
        // Arrange
        CapturingLogExporter exporter = new();
        using (ILoggerFactory factory = CreateFactory(exporter))
        {
            // Act
            factory.CreateLogger(Category).Log(level, new EventId(1), "boom");
        }

        // Assert
        CapturingLogExporter.ExportedLog log = await Assert.That(exporter.Exported).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(log.Attributes["AssemblyVersion"]).IsEqualTo("4.5.6.0");
            await Assert.That(log.Attributes["FileVersion"]).IsEqualTo("4.5.6.789");
            await Assert.That(log.Attributes["VSTSBuildType"]).IsEqualTo("Production");
            await Assert.That(log.Attributes["VSTS.Build.Date"]).IsEqualTo("2026-11-27 10:00:00");
        }
    }

    [Test]
    [Arguments(LogLevel.Trace)]
    [Arguments(LogLevel.Debug)]
    [Arguments(LogLevel.Information)]
    [Arguments(LogLevel.Warning)]
    public async Task BelowError_IsExportedWithoutTheVersions(LogLevel level)
    {
        // Arrange
        CapturingLogExporter exporter = new();
        using (ILoggerFactory factory = CreateFactory(exporter))
        {
            // Act
            factory.CreateLogger(Category).Log(level, new EventId(1), "fine");
        }

        // Assert
        CapturingLogExporter.ExportedLog log = await Assert.That(exporter.Exported).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(log.Attributes.ContainsKey("AssemblyVersion")).IsFalse();
            await Assert.That(log.Attributes.ContainsKey("FileVersion")).IsFalse();
            await Assert.That(log.Attributes.ContainsKey("VSTSBuildType")).IsFalse();
            await Assert.That(log.Attributes.ContainsKey("VSTS.Build.Date")).IsFalse();
        }
    }

    [Test]
    public async Task SourceGeneratedAttributesAndScopes_AreKept()
    {
        // Arrange
        CapturingLogExporter exporter = new();
        using (ILoggerFactory factory = CreateFactory(exporter))
        {
            ILogger logger = factory.CreateLogger(Category);

            // Act
            using (logger.BeginScope(new StructuredScope(new KeyValuePair<string, object>("OrderId", "ORD-7"))))
            {
                logger.OrderRejected("ORD-7", "basket is empty");
            }
        }

        // Assert
        CapturingLogExporter.ExportedLog log = await Assert.That(exporter.Exported).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(log.EventId).IsEqualTo(FunctionsLogEvents.OrderRejected);
            await Assert.That(log.Attributes["OrderId"]).IsEqualTo("ORD-7");
            await Assert.That(log.Attributes["Reason"]).IsEqualTo("basket is empty");
            await Assert.That(log.Attributes["AssemblyVersion"]).IsEqualTo("4.5.6.0");
            await Assert.That(log.Scopes["OrderId"]).IsEqualTo("ORD-7");
        }
    }

    [Test]
    public async Task RegisteredAfterTheExporter_HasNoEffect_SoOrderMatters()
    {
        // Arrange: the wrong order, exporter first
        CapturingLogExporter exporter = new();
        using (ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddOpenTelemetry(otel =>
               {
                   otel.AddProcessor(new SimpleLogRecordExportProcessor(exporter));
                   otel.AddProcessor(new BuildInfoLogProcessor(Build));
               })))
        {
            // Act
            factory.CreateLogger(Category).LogError("too late");
        }

        // Assert
        CapturingLogExporter.ExportedLog log = await Assert.That(exporter.Exported).HasSingleItem();
        await Assert.That(log.Attributes.ContainsKey("AssemblyVersion")).IsFalse();
    }

    [Test]
    public async Task OnEnd_DoesNotChangeTheOriginalAttributeList()
    {
        // Arrange: a processor ahead of ours keeps a reference to the list it saw
        IReadOnlyList<KeyValuePair<string, object?>>? seenBefore = null;
        int countBefore = 0;
        CapturingLogExporter exporter = new();
        using (ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddOpenTelemetry(otel =>
               {
                   otel.AddProcessor(new DelegateProcessor(record =>
                   {
                       seenBefore = record.Attributes;
                       countBefore = record.Attributes?.Count ?? 0;
                   }));
                   otel.AddProcessor(new BuildInfoLogProcessor(Build));
                   otel.AddProcessor(new SimpleLogRecordExportProcessor(exporter));
               })))
        {
            // Act
            factory.CreateLogger(Category).OrderRejected("ORD-8", "no stock");
        }

        // Assert
        await Assert.That(seenBefore).IsNotNull();
        await Assert.That(seenBefore!.Count).IsEqualTo(countBefore);
    }

    [Test]
    public async Task Constructor_RejectsNull()
    {
        await Assert.That(() => new BuildInfoLogProcessor(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task OnEnd_RejectsNull()
    {
        await Assert.That(static () =>
        {
            using BuildInfoLogProcessor processor = new(Build);
            processor.OnEnd(null!);
        }).Throws<ArgumentNullException>();
    }

    private static ILoggerFactory CreateFactory(CapturingLogExporter exporter) =>
        LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Trace)
            .AddOpenTelemetry(otel =>
            {
                otel.IncludeScopes = true;
                otel.AddProcessor(new BuildInfoLogProcessor(Build));
                otel.AddProcessor(new SimpleLogRecordExportProcessor(exporter));
            }));

    private sealed class DelegateProcessor(Action<LogRecord> onEnd) : BaseProcessor<LogRecord>
    {
        public override void OnEnd(LogRecord data) => onEnd(data);
    }
}
