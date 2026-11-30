namespace OrderFlow.Tests.TestSupport;

/// <summary>
/// The real pipeline with every service writing to one shared <see cref="FakeLogCollector"/>, so a
/// test can assert on the whole event sequence of one order. Build a new harness per test: TUnit
/// runs tests in parallel, and a shared collector would mix their records.
/// </summary>
internal sealed class PipelineHarness
{
    public PipelineHarness(OrderFlowOptions? options = null, FakeLogCollector? collector = null)
    {
        IOptions<OrderFlowOptions> wrapped = TestData.Options(options);
        FixedJitterSource jitter = new();

        Collector = collector ?? new FakeLogCollector();
        Processor = new OrderProcessor(
            new FakeLogger<OrderProcessor>(Collector),
            new OrderValidator(new FakeLogger<OrderValidator>(Collector), wrapped),
            new InventoryService(new FakeLogger<InventoryService>(Collector), jitter),
            new PaymentGateway(new FakeLogger<PaymentGateway>(Collector), wrapped, jitter),
            new ShippingService(new FakeLogger<ShippingService>(Collector), jitter));
    }

    public FakeLogCollector Collector { get; }

    public OrderProcessor Processor { get; }

    public IReadOnlyList<FakeLogRecord> Records => Collector.GetSnapshot();

    public Task<OrderOutcome> ProcessAsync(string orderId, CancellationToken cancellationToken = default) =>
        Processor.ProcessAsync(TestData.Order(orderId), TestData.BatchId, cancellationToken);
}
