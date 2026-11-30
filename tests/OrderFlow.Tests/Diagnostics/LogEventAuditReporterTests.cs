namespace OrderFlow.Tests.Diagnostics;

public sealed class LogEventAuditReporterTests
{
    private const string AppCategory = "OrderFlow.Services.OrderProcessor";

    [Test]
    public async Task Report_WritesHeaderRowsMismatchesAndTotals()
    {
        // Arrange
        (LogEventAuditReporter reporter, LogEventAuditSink sink, FakeLogCollector collector) = CreateReporter();
        sink.Record(AppCategory, LogLevel.Information, new EventId(LogEvents.Intake.ValidationSucceeded, "ValidationSucceeded"));
        sink.Record(AppCategory, LogLevel.Information, new EventId(LogEvents.Intake.ValidationSucceeded, "ValidationSucceeded"));
        sink.Record(AppCategory, LogLevel.Warning, new EventId(4242));

        // Act
        reporter.Report();

        // Assert
        IReadOnlyList<FakeLogRecord> records = collector.GetSnapshot();

        FakeLogRecord header = await Assert.That(records.WithEventId(LogEvents.Audit.AuditReportStarted)).HasSingleItem();
        FakeLogRecord mismatch = await Assert.That(records.WithEventId(LogEvents.Audit.EventIdCatalogMismatch)).HasSingleItem();
        FakeLogRecord totals = await Assert.That(records.WithEventId(LogEvents.Audit.AuditReportCompleted)).HasSingleItem();

        using (Assert.Multiple())
        {
            await Assert.That(header.GetState("DistinctEventIds")).IsEqualTo("2");
            await Assert.That(header.GetState("TotalRecords")).IsEqualTo("3");
            await Assert.That(header.GetState("UnusedEventIds")).IsEqualTo($"{LogEventCatalog.Count - 1}");

            await Assert.That(mismatch.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(mismatch.GetState("EventId")).IsEqualTo("4242");

            await Assert.That(totals.GetState("Information")).IsEqualTo("2");
            await Assert.That(totals.GetState("Warning")).IsEqualTo("1");
            await Assert.That(totals.GetState("Critical")).IsEqualTo("0");

            // Two counted rows plus one row per declared id that never fired.
            await Assert.That(records.WithEventId(LogEvents.Audit.AuditRow)).Count().IsEqualTo(2 + LogEventCatalog.Count - 1);
            await Assert.That(records.WithEventId(LogEvents.Audit.TimingProbe)).Count().IsEqualTo(1);
        }
    }

    [Test]
    [Arguments(LogEvents.Lifecycle.AppStarting, "(not emitted)")]
    [Arguments(LogEvents.Audit.AuditRow, "(not counted)")]
    public async Task Report_LabelsUnusedIds_SeparatingTheReportersOwnIds(int eventId, string expectedLabel)
    {
        // Arrange
        (LogEventAuditReporter reporter, _, FakeLogCollector collector) = CreateReporter();

        // Act
        reporter.Report();

        // Assert
        FakeLogRecord row = await Assert.That(collector.GetSnapshot()
                .WithEventId(LogEvents.Audit.AuditRow)
                .Where(record => record.GetState("EmittedEventId") == eventId.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .HasSingleItem();

        await Assert.That(row.GetState("Level")).IsEqualTo(expectedLabel);
    }

    [Test]
    public async Task Report_WritesUnderTheIgnoredCategory_SoTheSinkDoesNotCountIt()
    {
        // Arrange: the sink is also attached as a provider, the way Program.cs wires it
        LogEventAuditSink sink = new();
        FakeLogCollector collector = new();
        using ILoggerFactory factory = LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Trace)
            .AddProvider(new FakeLoggerProvider(collector))
            .AddProvider(new LogEventAuditProvider(sink)));
        LogEventAuditReporter reporter = new(factory, sink);

        // Act
        reporter.Report();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(collector.LatestRecord.Category).StartsWith(LogEventAuditSink.IgnoredCategoryPrefix);
            await Assert.That(sink.TotalRecords).IsEqualTo(0L);
        }
    }

    [Test]
    public async Task Constructor_RejectsANullFactory()
    {
        await Assert.That(() => new LogEventAuditReporter(null!, new LogEventAuditSink()))
            .Throws<ArgumentNullException>();
    }

    private static (LogEventAuditReporter Reporter, LogEventAuditSink Sink, FakeLogCollector Collector) CreateReporter()
    {
        LogEventAuditSink sink = new();
        FakeLogCollector collector = new();

        // The reporter creates its own logger from the factory, so capture through a provider.
        ILoggerFactory factory = LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Trace)
            .AddProvider(new FakeLoggerProvider(collector)));

        return (new LogEventAuditReporter(factory, sink), sink, collector);
    }
}
