namespace OrderFlow.Tests.Diagnostics;

public sealed class PipelineLogTests
{
    [Test]
    public async Task SnapshotCaptured_WritesEvent6007AtTrace_WhenTraceIsEnabled()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        logger.SnapshotCaptured("Order", "ORD-1", new { Lines = 2 });

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Pipeline.SnapshotCaptured);
            await Assert.That(record.Id.Name).IsEqualTo("SnapshotCaptured");
            await Assert.That(record.Level).IsEqualTo(LogLevel.Trace);
            await Assert.That(record.GetState("Snapshot")).IsEqualTo("{ Lines = 2 }");
        }
    }

    [Test]
    public async Task SnapshotCaptured_WritesNothing_WhenTraceIsDisabled()
    {
        // Arrange
        FakeLogger logger = new();
        logger.ControlLevel(LogLevel.Trace, enabled: false);

        // Act
        logger.SnapshotCaptured("Order", "ORD-1", new { Lines = 2 });

        // Assert
        await Assert.That(logger.Collector.Count).IsEqualTo(0);
    }

    [Test]
    public async Task SnapshotCaptured_SubstitutesAPlaceholder_ForANullSnapshot()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        logger.SnapshotCaptured<object?>("Order", "ORD-1", null);

        // Assert
        await Assert.That(logger.Collector.LatestRecord.GetState("Snapshot")).IsEqualTo("<null>");
    }

    [Test]
    [Arguments(LogLevel.Information)]
    [Arguments(LogLevel.Warning)]
    [Arguments(LogLevel.Error)]
    [Arguments(LogLevel.Critical)]
    public async Task OrderOutcomeRecorded_LogsAtTheLevelTheCallerChooses(LogLevel level)
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        logger.OrderOutcomeRecorded(level, "ORD-1", "Completed", "done", 1.5);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Pipeline.OrderOutcomeRecorded);
            await Assert.That(record.Level).IsEqualTo(level);
        }
    }

    [Test]
    public async Task CompensationFailed_AttachesThePrimaryFailureAndLogsTheCompensationErrorAsState()
    {
        // Arrange
        FakeLogger logger = new();
        HttpRequestException primary = new("carrier 500");
        InvalidOperationException compensation = new("release refused");

        // Act
        logger.CompensationFailed(primary, "ORD-1", "dispatch", compensation);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Level).IsEqualTo(LogLevel.Error);
            await Assert.That(record.Exception).IsSameReferenceAs(primary);
            await Assert.That(record.GetState("CompensationError")).Contains("release refused");
        }
    }
}
