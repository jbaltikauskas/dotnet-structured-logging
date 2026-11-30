namespace OrderFlow.Tests.Services;

public sealed class OrderValidatorTests
{
    [Test]
    public async Task ValidOrder_LogsReceivedStartedSucceededAndCompleted()
    {
        // Arrange
        FakeLogger<OrderValidator> logger = new();
        OrderValidator validator = new(logger, TestData.Options());

        // Act
        var result = validator.Validate(TestData.Order("ORD-1001"));

        // Assert
        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        using (Assert.Multiple())
        {
            await Assert.That(result.IsValid).IsTrue();
            await Assert.That(records.WithEventId(LogEvents.Intake.OrderReceived)).Count().IsEqualTo(1);
            await Assert.That(records.WithEventId(LogEvents.Intake.ValidationStarted)).Count().IsEqualTo(1);
            await Assert.That(records.WithEventId(LogEvents.Intake.ValidationSucceeded)).Count().IsEqualTo(1);
            await Assert.That(records.WithEventId(LogEvents.Intake.ValidationCompleted)).Count().IsEqualTo(1);
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Intake.OrderRejected);
            await Assert.That(records).DoesNotContain(r => r.Level >= LogLevel.Warning);
        }
    }

    [Test]
    public async Task ValidOrder_ChecksEveryRuleAtTrace()
    {
        // Arrange: ORD-1001 has two lines, so quantity and price rules run twice each
        FakeLogger<OrderValidator> logger = new();
        OrderValidator validator = new(logger, TestData.Options());

        // Act
        validator.Validate(TestData.Order("ORD-1001"));

        // Assert
        IReadOnlyList<FakeLogRecord> checks = logger.Collector.GetSnapshot().WithEventId(LogEvents.Intake.FieldChecked);
        using (Assert.Multiple())
        {
            await Assert.That(checks).Count().IsEqualTo(8);
            await Assert.That(checks).All(record => record.Level == LogLevel.Trace && record.GetState("Verdict") == "pass");
        }
    }

    [Test]
    public async Task InvalidOrder_LogsFiveIssuesThenARejection()
    {
        // Arrange
        FakeLogger<OrderValidator> logger = new();
        OrderValidator validator = new(logger, TestData.Options());

        // Act
        var result = validator.Validate(TestData.Order("ORD-1002"));

        // Assert
        await Assert.That(result.IsValid).IsFalse();

        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        await Assert.That(records.WithEventId(LogEvents.Intake.ValidationIssueFound)).Count().IsEqualTo(5);

        FakeLogRecord rejection = await Assert.That(records.WithEventId(LogEvents.Intake.OrderRejected)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(rejection.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(rejection.Id.Name).IsEqualTo("OrderRejectedByValidation");
            await Assert.That(rejection.GetState("IssueCount")).IsEqualTo("5");
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Intake.ValidationSucceeded);
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Intake.HighValueOrderFlagged);
        }
    }

    [Test]
    [Arguments("QTY_INVALID")]
    [Arguments("PRICE_INVALID")]
    [Arguments("EMAIL_INVALID")]
    [Arguments("CURRENCY_INVALID")]
    [Arguments("ADDRESS_INCOMPLETE")]
    public async Task InvalidOrder_ReportsEachIssueCodeExactlyOnce(string code)
    {
        // Arrange
        FakeLogger<OrderValidator> logger = new();
        OrderValidator validator = new(logger, TestData.Options());

        // Act
        validator.Validate(TestData.Order("ORD-1002"));

        // Assert
        IReadOnlyList<FakeLogRecord> issues = logger.Collector.GetSnapshot().WithEventId(LogEvents.Intake.ValidationIssueFound);
        await Assert.That(issues.Where(record => record.GetState("Code") == code)).HasSingleItem();
    }

    [Test]
    public async Task OrderWithoutLines_IsRejectedWithOrdEmpty()
    {
        // Arrange
        FakeLogger<OrderValidator> logger = new();
        OrderValidator validator = new(logger, TestData.Options());
        Order empty = TestData.Order("ORD-1001") with { Lines = [] };

        // Act
        var result = validator.Validate(empty);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Codes).IsEqualTo("ORD_EMPTY");
            await Assert.That(logger.Collector.GetSnapshot().WithEventId(LogEvents.Intake.OrderRejected)).Count().IsEqualTo(1);
        }
    }

    [Test]
    [Arguments(100, LogLevel.Warning)]
    [Arguments(50, LogLevel.Error)]
    public async Task OrderAboveThreshold_IsFlaggedAndEscalatesAboveDoubleTheThreshold(int threshold, LogLevel expectedLevel)
    {
        // Arrange: ORD-1001 totals 119.97
        FakeLogger<OrderValidator> logger = new();
        OrderValidator validator = new(logger, TestData.Options(new OrderFlowOptions { HighValueThreshold = threshold }));

        // Act
        validator.Validate(TestData.Order("ORD-1001"));

        // Assert
        FakeLogRecord flag = await Assert.That(logger.Collector.GetSnapshot().WithEventId(LogEvents.Intake.HighValueOrderFlagged)).HasSingleItem();
        await Assert.That(flag.Level).IsEqualTo(expectedLevel);
    }

    [Test]
    [Arguments(5_000)]
    [Arguments(120)]
    public async Task OrderAtOrBelowThreshold_IsNotFlagged(int threshold)
    {
        // Arrange: 119.97 is below both thresholds
        FakeLogger<OrderValidator> logger = new();
        OrderValidator validator = new(logger, TestData.Options(new OrderFlowOptions { HighValueThreshold = threshold }));

        // Act
        validator.Validate(TestData.Order("ORD-1001"));

        // Assert
        await Assert.That(logger.Collector.GetSnapshot()).DoesNotContain(r => r.Id.Id == LogEvents.Intake.HighValueOrderFlagged);
    }

    [Test]
    public async Task Validate_RejectsANullOrder()
    {
        // Arrange
        OrderValidator validator = new(new FakeLogger<OrderValidator>(), TestData.Options());

        // Act and assert
        await Assert.That(() => validator.Validate(null!)).Throws<ArgumentNullException>();
    }
}
