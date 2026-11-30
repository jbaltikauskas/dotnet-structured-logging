namespace OrderFlow.Tests.Diagnostics;

public sealed class LogEventAuditSinkTests
{
    private const string AppCategory = "OrderFlow.Services.OrderProcessor";

    [Test]
    public async Task Record_CountsRepeatedEventsUnderOneKey()
    {
        // Arrange
        LogEventAuditSink sink = new();
        EventId eventId = new(LogEvents.Intake.ValidationSucceeded, "ValidationSucceeded");

        // Act
        sink.Record(AppCategory, LogLevel.Information, eventId);
        sink.Record(AppCategory, LogLevel.Information, eventId);

        // Assert
        LogEventAuditRow row = await Assert.That(sink.Snapshot()).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(row.Count).IsEqualTo(2L);
            await Assert.That(row.Key).IsEqualTo(new LogEventKey(2005, "ValidationSucceeded", LogLevel.Information, AppCategory));
            await Assert.That(sink.TotalRecords).IsEqualTo(2L);
            await Assert.That(sink.DistinctEventIds).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Record_CountsTheSameIdAtTwoLevelsAsTwoRows()
    {
        // Arrange
        LogEventAuditSink sink = new();
        EventId eventId = new(LogEvents.Pipeline.OrderOutcomeRecorded, "OrderOutcomeRecorded");

        // Act
        sink.Record(AppCategory, LogLevel.Information, eventId);
        sink.Record(AppCategory, LogLevel.Critical, eventId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(sink.Snapshot()).Count().IsEqualTo(2);
            await Assert.That(sink.DistinctEventIds).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Record_IgnoresTheAuditCategory_SoTheReportCannotCountItself()
    {
        // Arrange
        LogEventAuditSink sink = new();

        // Act
        sink.Record($"{LogEventAuditSink.IgnoredCategoryPrefix}.EventIds", LogLevel.Information, new EventId(9002));

        // Assert
        await Assert.That(sink.TotalRecords).IsEqualTo(0L);
    }

    [Test]
    [Arguments(LogEvents.Payment.PaymentApproved, "PaymentApproved")]
    [Arguments(4242, "(unnamed)")]
    public async Task Record_FallsBackToTheCatalogName_WhenTheEventIdHasNoName(int eventId, string expectedName)
    {
        // Arrange
        LogEventAuditSink sink = new();

        // Act
        sink.Record(AppCategory, LogLevel.Information, new EventId(eventId));

        // Assert
        LogEventAuditRow row = await Assert.That(sink.Snapshot()).HasSingleItem();
        await Assert.That(row.Key.EventName).IsEqualTo(expectedName);
    }

    [Test]
    public async Task UnusedEventIds_ListsEveryDeclaredIdThatNeverFired()
    {
        // Arrange
        LogEventAuditSink sink = new();
        sink.Record(AppCategory, LogLevel.Information, new EventId(LogEvents.Lifecycle.AppStarting));

        // Act
        IReadOnlyList<LogEventDescriptor> unused = sink.UnusedEventIds();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(unused).Count().IsEqualTo(LogEventCatalog.Count - 1);
            await Assert.That(unused).DoesNotContain(descriptor => descriptor.EventId == LogEvents.Lifecycle.AppStarting);
        }
    }

    [Test]
    public async Task UnregisteredEventIds_ReportsOnlyOurCategoriesAndNonZeroIds()
    {
        // Arrange
        LogEventAuditSink sink = new();
        sink.Record(AppCategory, LogLevel.Warning, new EventId(4242));
        sink.Record(AppCategory, LogLevel.Error, new EventId(4242));
        sink.Record(AppCategory, LogLevel.Information, new EventId(0));
        sink.Record("Microsoft.Hosting.Lifetime", LogLevel.Information, new EventId(7777));
        sink.Record(AppCategory, LogLevel.Information, new EventId(LogEvents.Intake.OrderReceived));

        // Act
        IReadOnlyList<LogEventKey> unregistered = sink.UnregisteredEventIds();

        // Assert: one entry per (id, category), framework categories and id 0 excluded
        LogEventKey key = await Assert.That(unregistered).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(key.EventId).IsEqualTo(4242);
            await Assert.That(key.Category).IsEqualTo(AppCategory);
        }
    }

    [Test]
    public async Task CountsByLevel_ReportsEveryLevelIncludingZeroes()
    {
        // Arrange
        LogEventAuditSink sink = new();
        sink.Record(AppCategory, LogLevel.Warning, new EventId(2003));
        sink.Record(AppCategory, LogLevel.Warning, new EventId(2004));
        sink.Record(AppCategory, LogLevel.None, new EventId(2005));

        // Act
        IReadOnlyDictionary<LogLevel, long> byLevel = sink.CountsByLevel();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(byLevel).Count().IsEqualTo(6);
            await Assert.That(byLevel[LogLevel.Warning]).IsEqualTo(2L);
            await Assert.That(byLevel[LogLevel.Trace]).IsEqualTo(0L);
            await Assert.That(byLevel.ContainsKey(LogLevel.None)).IsFalse();
        }
    }

    [Test]
    public async Task Snapshot_IsOrderedByEventIdThenLevelThenCategory()
    {
        // Arrange
        LogEventAuditSink sink = new();
        sink.Record("OrderFlow.B", LogLevel.Information, new EventId(3000));
        sink.Record("OrderFlow.A", LogLevel.Information, new EventId(3000));
        sink.Record("OrderFlow.A", LogLevel.Debug, new EventId(3000));
        sink.Record("OrderFlow.A", LogLevel.Information, new EventId(1000));

        // Act
        List<(int, LogLevel, string)> order = [.. sink.Snapshot().Select(row => (row.Key.EventId, row.Key.Level, row.Key.Category))];

        // Assert
        await Assert.That(order).IsEquivalentTo(
            [
                (1000, LogLevel.Information, "OrderFlow.A"),
                (3000, LogLevel.Debug, "OrderFlow.A"),
                (3000, LogLevel.Information, "OrderFlow.A"),
                (3000, LogLevel.Information, "OrderFlow.B"),
            ],
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task Record_IsSafeUnderConcurrentWriters()
    {
        // Arrange
        LogEventAuditSink sink = new();
        const int Writers = 8;
        const int PerWriter = 500;

        // Act
        await Task.WhenAll(Enumerable.Range(0, Writers).Select(_ => Task.Run(() =>
        {
            for (int i = 0; i < PerWriter; i++)
            {
                sink.Record(AppCategory, LogLevel.Information, new EventId(2005, "ValidationSucceeded"));
            }
        })));

        // Assert
        await Assert.That(sink.TotalRecords).IsEqualTo((long)Writers * PerWriter);
    }
}
