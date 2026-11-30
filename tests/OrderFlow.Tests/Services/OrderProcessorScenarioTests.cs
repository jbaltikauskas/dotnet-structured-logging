namespace OrderFlow.Tests.Services;

/// <summary>
/// The whole pipeline, one sample order per scenario. The seven sample orders are a scenario
/// table, so the terminal outcome and the severity of 6003 are asserted per row.
/// </summary>
public sealed class OrderProcessorScenarioTests
{
    [Test]
    [Arguments("ORD-1001", OrderStatus.Completed, LogLevel.Information)]
    [Arguments("ORD-1002", OrderStatus.Rejected, LogLevel.Warning)]
    [Arguments("ORD-1003", OrderStatus.Backordered, LogLevel.Warning)]
    [Arguments("ORD-1004", OrderStatus.Completed, LogLevel.Information)]
    [Arguments("ORD-1005", OrderStatus.PaymentDeclined, LogLevel.Error)]
    [Arguments("ORD-1006", OrderStatus.Failed, LogLevel.Critical)]
    [Arguments("ORD-1007", OrderStatus.Failed, LogLevel.Critical)]
    public async Task Order_EndsWithTheExpectedOutcomeAndSeverity(
        string orderId, OrderStatus expectedStatus, LogLevel expectedLevel)
    {
        // Arrange
        PipelineHarness harness = new();

        // Act
        OrderOutcome outcome = await harness.ProcessAsync(orderId);

        // Assert
        await Assert.That(outcome.Status).IsEqualTo(expectedStatus);

        FakeLogRecord summary = await Assert
            .That(harness.Records.WithEventId(LogEvents.Pipeline.OrderOutcomeRecorded))
            .HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(summary.Level).IsEqualTo(expectedLevel);
            await Assert.That(summary.GetState("Status")).IsEqualTo(expectedStatus.ToString());
            await Assert.That(summary.GetState("OrderId")).IsEqualTo(orderId);
        }
    }

    [Test]
    public async Task CompletedOrder_EntersAndCompletesAllFourStages()
    {
        // Arrange
        PipelineHarness harness = new();

        // Act
        OrderOutcome outcome = await harness.ProcessAsync("ORD-1001");

        // Assert
        IReadOnlyList<FakeLogRecord> records = harness.Records;
        FakeLogRecord completed = await Assert.That(records.WithEventId(LogEvents.Pipeline.OrderCompleted)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(records.WithEventId(LogEvents.Pipeline.StageEntered).Select(r => r.GetState("Stage") ?? string.Empty))
                .IsEquivalentTo(["validate", "reserve", "authorize", "dispatch"], CollectionOrdering.Matching);
            await Assert.That(records.WithEventId(LogEvents.Pipeline.StageCompleted)).Count().IsEqualTo(4);
            await Assert.That(records.WithEventId(LogEvents.Pipeline.SnapshotCaptured)).Count().IsEqualTo(1);
            await Assert.That(completed.GetState("TrackingNumber")).IsEqualTo(outcome.TrackingNumber);
            await Assert.That(records).DoesNotContain(r => r.Level >= LogLevel.Error);
        }
    }

    [Test]
    public async Task RejectedOrder_SkipsTheRemainingThreeStages()
    {
        // Arrange
        PipelineHarness harness = new();

        // Act
        await harness.ProcessAsync("ORD-1002");

        // Assert
        FakeLogRecord skipped = await Assert.That(harness.Records.WithEventId(LogEvents.Pipeline.StagesSkipped)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(skipped.GetState("SkippedCount")).IsEqualTo("3");
            await Assert.That(harness.Records).DoesNotContain(r => r.Id.Id == LogEvents.Inventory.StockLookupStarted);
            await Assert.That(harness.Records).DoesNotContain(r => r.Id.Id == LogEvents.Payment.AuthorizationStarted);
        }
    }

    [Test]
    public async Task BackorderedOrder_AbortsThePipelineAtReserveWithoutCharging()
    {
        // Arrange
        PipelineHarness harness = new();

        // Act
        await harness.ProcessAsync("ORD-1003");

        // Assert
        FakeLogRecord aborted = await Assert.That(harness.Records.WithEventId(LogEvents.Pipeline.PipelineAborted)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(aborted.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(aborted.GetState("Stage")).IsEqualTo("reserve");
            await Assert.That(harness.Records).DoesNotContain(r => r.Id.Id == LogEvents.Payment.AuthorizationStarted);
        }
    }

    [Test]
    [Arguments("ORD-1005", "payment-Declined")]
    [Arguments("ORD-1007", "payment-GatewayUnavailable")]
    public async Task FailedPayment_ReleasesTheReservation(string orderId, string reason)
    {
        // Arrange
        PipelineHarness harness = new();

        // Act
        await harness.ProcessAsync(orderId);

        // Assert
        FakeLogRecord released = await Assert.That(harness.Records.WithEventId(LogEvents.Inventory.ReservationReleased)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(released.GetState("Reason")).IsEqualTo(reason);
            await Assert.That(harness.Records).DoesNotContain(r => r.Id.Id == LogEvents.Pipeline.CompensationFailed);
            await Assert.That(harness.Records).DoesNotContain(r => r.Id.Id == LogEvents.Shipping.ShipmentDispatched);
        }
    }

    [Test]
    public async Task CarrierFailureWithFailedCompensation_LogsBothAlertsWithTheOriginalCause()
    {
        // Arrange: ORD-1006 fails at dispatch and its reservation release fails too
        PipelineHarness harness = new();

        // Act
        OrderOutcome outcome = await harness.ProcessAsync("ORD-1006");

        // Assert
        IReadOnlyList<FakeLogRecord> records = harness.Records;
        FakeLogRecord unexpected = await Assert.That(records.WithEventId(LogEvents.Pipeline.UnexpectedPipelineError)).HasSingleItem();
        FakeLogRecord compensation = await Assert.That(records.WithEventId(LogEvents.Pipeline.CompensationFailed)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(outcome.Summary).IsEqualTo("HttpRequestException in stage dispatch");
            await Assert.That(unexpected.Level).IsEqualTo(LogLevel.Critical);
            await Assert.That(unexpected.Exception).IsTypeOf<HttpRequestException>();
            await Assert.That(unexpected.GetState("BatchId")).IsEqualTo(TestData.BatchId);
            await Assert.That(compensation.Exception).IsSameReferenceAs(unexpected.Exception);
            await Assert.That(compensation.GetState("CompensationError")).Contains("PW-88");
            await Assert.That(records.WithEventId(LogEvents.Inventory.ReservationReleaseFailed)).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task HighValueOrder_IsFlaggedAtError_WhenAboveDoubleTheThreshold()
    {
        // Arrange: ORD-1006 totals 15,992, more than twice the default 5,000
        PipelineHarness harness = new();

        // Act
        await harness.ProcessAsync("ORD-1006");

        // Assert
        FakeLogRecord flag = await Assert.That(harness.Records.WithEventId(LogEvents.Intake.HighValueOrderFlagged)).HasSingleItem();
        await Assert.That(flag.Level).IsEqualTo(LogLevel.Error);
    }

    [Test]
    public async Task Cancellation_PropagatesAndRecordsNoOutcome()
    {
        // Arrange
        PipelineHarness harness = new();
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();

        // Act and assert: cancellation is not an unexpected pipeline error
        await Assert.That(async () => await harness.ProcessAsync("ORD-1001", cancelled.Token)).Throws<OperationCanceledException>();
        await Assert.That(harness.Records).DoesNotContain(r => r.Id.Id == LogEvents.Pipeline.OrderOutcomeRecorded);
        await Assert.That(harness.Records).DoesNotContain(r => r.Id.Id == LogEvents.Pipeline.UnexpectedPipelineError);
    }

    [Test]
    public async Task EveryRecord_IsLoggedInsideTheOrderScope()
    {
        // Arrange
        PipelineHarness harness = new();

        // Act
        await harness.ProcessAsync("ORD-1001");

        // Assert: the processor's own records carry OrderId and CorrelationId through the scope
        List<FakeLogRecord> processorRecords = [.. harness.Records.Where(r => r.Category == typeof(OrderProcessor).FullName)];
        await Assert.That(processorRecords).IsNotEmpty();
        await Assert.That(processorRecords).All(record =>
            record.Scopes.Any(scope => scope is StructuredScope structured
                && structured.Any(pair => pair.Key == "CorrelationId" && (string)pair.Value == "corr-ord-1001")));
    }

    [Test]
    public async Task Process_RejectsANullOrder()
    {
        // Arrange
        PipelineHarness harness = new();

        // Act and assert
        await Assert.That(async () => await harness.Processor.ProcessAsync(null!, TestData.BatchId, CancellationToken.None))
            .Throws<ArgumentNullException>();
    }
}
