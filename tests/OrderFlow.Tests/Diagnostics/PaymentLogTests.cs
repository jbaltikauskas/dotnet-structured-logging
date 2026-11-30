namespace OrderFlow.Tests.Diagnostics;

public sealed class PaymentLogTests
{
    [Test]
    public async Task CircuitBreakerOpened_AttachesTheFirstExceptionAndLogsTheSecondAsState()
    {
        // Arrange
        FakeLogger logger = new();
        TimeoutException primary = new("primary down");
        InvalidOperationException fallback = new("fallback down");

        // Act
        logger.CircuitBreakerOpened(primary, "pay-primary", 3, "ORD-1", fallback);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Payment.CircuitBreakerOpened);
            await Assert.That(record.Level).IsEqualTo(LogLevel.Critical);
            await Assert.That(record.Exception).IsSameReferenceAs(primary);
            await Assert.That(record.GetState("FallbackError")).Contains("fallback down");
            await Assert.That(record.GetState("Failures")).IsEqualTo("3");
        }
    }

    [Test]
    [Arguments(LogLevel.Information)]
    [Arguments(LogLevel.Warning)]
    public async Task AuthorizationAttemptCompleted_LogsAtTheLevelTheCallerChooses(LogLevel level)
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        logger.AuthorizationAttemptCompleted(level, 2, 3, "ORD-1", "GatewayTimeout", 12);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Payment.AuthorizationAttemptCompleted);
            await Assert.That(record.Level).IsEqualTo(level);
        }
    }

    [Test]
    public async Task PaymentDeclined_UsesTheStableEventName()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        logger.PaymentDeclined("ORD-1", "51", "insufficient funds", isRetryable: false);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Name).IsEqualTo("PaymentDeclinedByIssuer");
            await Assert.That(record.Level).IsEqualTo(LogLevel.Error);
            await Assert.That(record.GetState("DeclineCode")).IsEqualTo("51");
            await Assert.That(record.GetState("IsRetryable")).IsEqualTo("False");
        }
    }

    [Test]
    public async Task AuthorizationStarted_LogsOnlyTheMaskedCard()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        logger.AuthorizationStarted(10m, "EUR", "ORD-1", "pay-primary", "****-****-****-4242", 0.041);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.GetState("MaskedCard")).IsEqualTo("****-****-****-4242");
            await Assert.That(record.Message).Contains("risk 4.1");
        }
    }
}
