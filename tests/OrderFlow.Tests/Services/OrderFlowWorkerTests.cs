namespace OrderFlow.Tests.Services;

public sealed class OrderFlowWorkerTests
{
    [Test]
    public async Task Worker_ProcessesTheConfiguredBatchTalliesOutcomesAndStopsTheHost()
    {
        // Arrange: the first two sample orders complete and get rejected
        PipelineHarness harness = new();
        FakeHostApplicationLifetime lifetime = new();
        using OrderFlowWorker worker = CreateWorker(harness, lifetime, batchSize: 2);

        // Act
        await RunToCompletionAsync(worker, CancellationToken.None);

        // Assert
        IReadOnlyList<FakeLogRecord> records = harness.Records;
        FakeLogRecord starting = await Assert.That(records.WithEventId(LogEvents.Lifecycle.BatchStarting)).HasSingleItem();
        FakeLogRecord completed = await Assert.That(records.WithEventId(LogEvents.Lifecycle.BatchCompleted)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(starting.GetState("OrderCount")).IsEqualTo("2");
            await Assert.That(completed.GetState("Completed")).IsEqualTo("1");
            await Assert.That(completed.GetState("Rejected")).IsEqualTo("1");
            await Assert.That(completed.GetState("Failed")).IsEqualTo("0");
            await Assert.That(records.WithEventId(LogEvents.Pipeline.OrderOutcomeRecorded)).Count().IsEqualTo(2);
            await Assert.That(lifetime.StopRequested).IsTrue();
        }
    }

    [Test]
    public async Task Worker_StopsBetweenOrdersAndLogsTheShutdownSignal_WhenCancelled()
    {
        // Arrange: cancel as soon as the first order's outcome is logged. Nothing between that log
        // and the worker's token check awaits, so the worker stops after exactly one order.
        using CancellationTokenSource stopping = new();
        var collector = FakeLogCollector.Create(new FakeLogCollectorOptions
        {
            OutputSink = line =>
            {
                if (line.Contains("Outcome for order", StringComparison.Ordinal))
                {
                    stopping.Cancel();
                }
            },
        });
        PipelineHarness harness = new(collector: collector);
        FakeHostApplicationLifetime lifetime = new();
        using OrderFlowWorker worker = CreateWorker(harness, lifetime, batchSize: 0);

        // Act
        await RunToCompletionAsync(worker, stopping.Token);

        // Assert
        IReadOnlyList<FakeLogRecord> records = harness.Records;
        FakeLogRecord signal = await Assert.That(records.WithEventId(LogEvents.Lifecycle.ShutdownSignalReceived)).HasSingleItem();
        FakeLogRecord completed = await Assert.That(records.WithEventId(LogEvents.Lifecycle.BatchCompleted)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(signal.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(signal.GetState("Signal")).IsEqualTo("cancellation-token");
            await Assert.That(records.WithEventId(LogEvents.Pipeline.OrderOutcomeRecorded)).Count().IsEqualTo(1);
            await Assert.That(completed.GetState("Completed")).IsEqualTo("1");
            await Assert.That(lifetime.StopRequested).IsTrue();
        }
    }

    [Test]
    public async Task Worker_LogsTheBatchInsideABatchScope()
    {
        // Arrange
        PipelineHarness harness = new();
        using OrderFlowWorker worker = CreateWorker(harness, new FakeHostApplicationLifetime(), batchSize: 1);

        // Act
        await RunToCompletionAsync(worker, CancellationToken.None);

        // Assert
        FakeLogRecord completed = await Assert.That(harness.Records.WithEventId(LogEvents.Lifecycle.BatchCompleted)).HasSingleItem();
        await Assert.That(completed.Scopes.OfType<StructuredScope>().SelectMany(scope => scope).Select(pair => pair.Key))
            .Contains("BatchId");
    }

    private static OrderFlowWorker CreateWorker(PipelineHarness harness, IHostApplicationLifetime lifetime, int batchSize) =>
        new(
            new FakeLogger<OrderFlowWorker>(harness.Collector),
            harness.Processor,
            TestData.Options(new OrderFlowOptions { BatchSize = batchSize, DelayBetweenOrdersMs = 0 }),
            lifetime);

    private static async Task RunToCompletionAsync(OrderFlowWorker worker, CancellationToken cancellationToken)
    {
        await worker.StartAsync(cancellationToken);
        await worker.ExecuteTask!;
    }
}
