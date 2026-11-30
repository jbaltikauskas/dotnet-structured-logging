namespace OrderFlow.Tests.Diagnostics;

public sealed class AppAndAuditLogTests
{
    [Test]
    public async Task UnhandledExceptionObserved_AttachesTheExceptionAtCritical()
    {
        // Arrange
        FakeLogger logger = new();
        InvalidOperationException failure = new("boom");

        // Act
        logger.UnhandledExceptionObserved(failure, "AppDomain", isTerminating: true);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Lifecycle.UnhandledExceptionObserved);
            await Assert.That(record.Level).IsEqualTo(LogLevel.Critical);
            await Assert.That(record.Exception).IsSameReferenceAs(failure);
            await Assert.That(record.GetState("IsTerminating")).IsEqualTo("True");
        }
    }

    [Test]
    public async Task AuditRow_AlignsTheMessageButKeepsRawValuesInState()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        logger.AuditRow(2005, "ValidationSucceeded", "Intake", "Information", 3, "OrderFlow.X");

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Message).StartsWith("   2005 ValidationSucceeded ");
            await Assert.That(record.GetState("EmittedEventId")).IsEqualTo("2005");
            await Assert.That(record.GetState("EventName")).IsEqualTo("ValidationSucceeded");
        }
    }
}
