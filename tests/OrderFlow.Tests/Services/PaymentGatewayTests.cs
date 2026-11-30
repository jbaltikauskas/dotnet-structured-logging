namespace OrderFlow.Tests.Services;

public sealed class PaymentGatewayTests
{
    [Test]
    public async Task CleanOrder_IsApprovedOnTheFirstAttempt()
    {
        // Arrange
        FakeLogger<PaymentGateway> logger = new();
        PaymentGateway gateway = CreateGateway(logger);

        // Act
        PaymentResult result = await gateway.AuthorizeAsync(TestData.Order("ORD-1001"), CancellationToken.None);

        // Assert
        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        FakeLogRecord approved = await Assert.That(records.WithEventId(LogEvents.Payment.PaymentApproved)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(result.IsApproved).IsTrue();
            await Assert.That(result.Attempts).IsEqualTo(1);
            await Assert.That(approved.GetState("Attempts")).IsEqualTo("1");
            await Assert.That(records.WithEventId(LogEvents.Payment.IdempotencyKeyIssued)).Count().IsEqualTo(1);
            await Assert.That(records.WithEventId(LogEvents.Payment.AuthorizationStarted)).Count().IsEqualTo(1);
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Payment.TransientGatewayFailure);
        }
    }

    [Test]
    public async Task TwoTransientFailures_RetryTwiceThenApprove()
    {
        // Arrange: ORD-1004 times out twice
        FakeLogger<PaymentGateway> logger = new();
        PaymentGateway gateway = CreateGateway(logger);

        // Act
        PaymentResult result = await gateway.AuthorizeAsync(TestData.Order("ORD-1004"), CancellationToken.None);

        // Assert
        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        using (Assert.Multiple())
        {
            await Assert.That(result.IsApproved).IsTrue();
            await Assert.That(result.Attempts).IsEqualTo(3);
            await Assert.That(records.WithEventId(LogEvents.Payment.TransientGatewayFailure)).Count().IsEqualTo(2);
            await Assert.That(records.WithEventId(LogEvents.Payment.RetryScheduled)).Count().IsEqualTo(2);
            await Assert.That(records.WithEventId(LogEvents.Payment.TransientGatewayFailure))
                .All(record => record.Level == LogLevel.Warning && record.Exception is TimeoutException);
        }
    }

    [Test]
    public async Task AttemptLevel_IsInformationFirstThenWarningForRetries()
    {
        // Arrange
        FakeLogger<PaymentGateway> logger = new();
        PaymentGateway gateway = CreateGateway(logger);

        // Act
        await gateway.AuthorizeAsync(TestData.Order("ORD-1004"), CancellationToken.None);

        // Assert: one gateway call is sequential, so the order of its records is deterministic
        List<LogLevel> levels = [.. logger.Collector.GetSnapshot()
            .WithEventId(LogEvents.Payment.AuthorizationAttemptCompleted)
            .Select(record => record.Level)];

        await Assert.That(levels).IsEquivalentTo([LogLevel.Information, LogLevel.Warning, LogLevel.Information], CollectionOrdering.Matching);
    }

    [Test]
    public async Task DeclinedPayment_Logs4004AtErrorAndIsNotRetried()
    {
        // Arrange: ORD-1005 is declined by the voucher issuer
        FakeLogger<PaymentGateway> logger = new();
        PaymentGateway gateway = CreateGateway(logger);

        // Act
        PaymentResult result = await gateway.AuthorizeAsync(TestData.Order("ORD-1005"), CancellationToken.None);

        // Assert
        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        FakeLogRecord declined = await Assert.That(records.WithEventId(LogEvents.Payment.PaymentDeclined)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(result.IsApproved).IsFalse();
            await Assert.That(result.Outcome).IsEqualTo("Declined");
            await Assert.That(result.DeclineCode).IsEqualTo("51");
            await Assert.That(declined.Level).IsEqualTo(LogLevel.Error);
            await Assert.That(declined.Id.Name).IsEqualTo("PaymentDeclinedByIssuer");
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Payment.RetryScheduled);
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Payment.PaymentApproved);
        }
    }

    [Test]
    public async Task GatewayDown_OpensTheCircuit_AndLogsEvent4007AtCritical()
    {
        // Arrange: ORD-1007 fails on every attempt
        FakeLogger<PaymentGateway> logger = new();
        PaymentGateway gateway = CreateGateway(logger);

        // Act
        PaymentResult result = await gateway.AuthorizeAsync(TestData.Order("ORD-1007"), CancellationToken.None);

        // Assert
        await Assert.That(result.IsApproved).IsFalse();

        FakeLogRecord record = await Assert
            .That(logger.Collector.GetSnapshot().WithEventId(LogEvents.Payment.CircuitBreakerOpened))
            .HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(result.Outcome).IsEqualTo("GatewayUnavailable");
            await Assert.That(record.Level).IsEqualTo(LogLevel.Critical);
            await Assert.That(record.Exception).IsTypeOf<TimeoutException>();
            await Assert.That(record.GetState("FallbackError")).Contains("pay-fallback");
        }
    }

    [Test]
    [Arguments(1, 0)]
    [Arguments(2, 1)]
    [Arguments(4, 3)]
    public async Task GatewayDown_TriesExactlyMaxAttemptsTimes(int maxAttempts, int expectedRetries)
    {
        // Arrange
        FakeLogger<PaymentGateway> logger = new();
        PaymentGateway gateway = CreateGateway(logger, new OrderFlowOptions { MaxPaymentAttempts = maxAttempts });

        // Act
        PaymentResult result = await gateway.AuthorizeAsync(TestData.Order("ORD-1007"), CancellationToken.None);

        // Assert
        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        FakeLogRecord circuit = await Assert.That(records.WithEventId(LogEvents.Payment.CircuitBreakerOpened)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(result.Attempts).IsEqualTo(maxAttempts);
            await Assert.That(records.WithEventId(LogEvents.Payment.TransientGatewayFailure)).Count().IsEqualTo(maxAttempts);
            await Assert.That(records.WithEventId(LogEvents.Payment.RetryScheduled)).Count().IsEqualTo(expectedRetries);
            await Assert.That(circuit.GetState("Failures")).IsEqualTo($"{maxAttempts}");
        }
    }

    [Test]
    public async Task Authorize_PropagatesCancellation()
    {
        // Arrange
        FakeLogger<PaymentGateway> logger = new();
        PaymentGateway gateway = CreateGateway(logger);
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();

        // Act and assert
        await Assert.That(async () => await gateway.AuthorizeAsync(TestData.Order("ORD-1001"), cancelled.Token))
            .Throws<OperationCanceledException>();
        await Assert.That(logger.Collector.GetSnapshot()).DoesNotContain(r => r.Id.Id == LogEvents.Payment.PaymentApproved);
    }

    [Test]
    public async Task Authorize_RejectsANullOrder()
    {
        // Arrange
        PaymentGateway gateway = CreateGateway(new FakeLogger<PaymentGateway>());

        // Act and assert
        await Assert.That(async () => await gateway.AuthorizeAsync(null!, CancellationToken.None)).Throws<ArgumentNullException>();
    }

    private static PaymentGateway CreateGateway(FakeLogger<PaymentGateway> logger, OrderFlowOptions? options = null) =>
        new(logger, TestData.Options(options), new FixedJitterSource());
}
