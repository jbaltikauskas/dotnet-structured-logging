namespace OrderFlow.Tests.Diagnostics;

public sealed class IntakeLogTests
{
    [Test]
    public async Task ValidationSucceeded_WritesEvent2005AtInformation()
    {
        // Arrange
        FakeLogger logger = new();
        IntakeLog log = new(logger);

        // Act
        log.ValidationSucceeded("ORD-1");

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Intake.ValidationSucceeded);
            await Assert.That(record.Id.Name).IsEqualTo("ValidationSucceeded");
            await Assert.That(record.Level).IsEqualTo(LogLevel.Information);
            await Assert.That(record.Message).IsEqualTo("Order ORD-1 passed validation");
        }
    }

    [Test]
    public async Task ValidationSucceeded_KeepsTheTemplateAndPlaceholderInStructuredState()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        new IntakeLog(logger).ValidationSucceeded("ORD-1");

        // Assert: looked up by key, never by position (docs/10, section 3.1)
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.GetState("OrderId")).IsEqualTo("ORD-1");
            await Assert.That(record.GetState("{OriginalFormat}")).IsEqualTo("Order {OrderId} passed validation");
        }
    }

    [Test]
    public async Task OrderRejected_UsesTheStableEventNameInsteadOfTheMethodName()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        new IntakeLog(logger).OrderRejected("ORD-2", 2, "QTY_INVALID,EMAIL_INVALID");

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Intake.OrderRejected);
            await Assert.That(record.Id.Name).IsEqualTo("OrderRejectedByValidation");
            await Assert.That(record.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(record.GetState("IssueCount")).IsEqualTo("2");
            await Assert.That(record.GetState("Codes")).IsEqualTo("QTY_INVALID,EMAIL_INVALID");
        }
    }

    [Test]
    [Arguments(LogLevel.Warning)]
    [Arguments(LogLevel.Error)]
    public async Task HighValueOrderFlagged_LogsAtTheLevelTheCallerChooses(LogLevel level)
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        new IntakeLog(logger).HighValueOrderFlagged(level, "ORD-3", 12_000m, "EUR", 5_000m);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Intake.HighValueOrderFlagged);
            await Assert.That(record.Level).IsEqualTo(level);
        }
    }

    [Test]
    public async Task OrderReceived_FormatsTheTotalWithTwoDecimals()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        new IntakeLog(logger).OrderReceived("ORD-4", "CUST-1", 3, 1234.5m, "EUR", "Card");

        // Assert: the F2 specifier is part of the contract for this message
        await Assert.That(logger.Collector.LatestRecord.Message).Contains("total 1234.50 EUR");
    }

    [Test]
    public async Task FieldChecked_IsSkipped_WhenTraceIsDisabled()
    {
        // Arrange
        FakeLogger logger = new();
        logger.ControlLevel(LogLevel.Trace, enabled: false);

        // Act
        new IntakeLog(logger).FieldChecked("rule", "Field", "ORD-5", "pass");

        // Assert
        await Assert.That(logger.Collector.Count).IsEqualTo(0);
    }
}
