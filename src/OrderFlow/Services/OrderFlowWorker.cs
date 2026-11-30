namespace OrderFlow.Services;

/// <summary>Hosted service that runs the sample batch once and then stops the application.</summary>
public sealed class OrderFlowWorker(
    ILogger<OrderFlowWorker> logger,
    OrderProcessor processor,
    IOptions<OrderFlowOptions> options,
    IHostApplicationLifetime lifetime) : BackgroundService
{
    private readonly OrderFlowOptions _options = options.Value;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        string batchId = $"BATCH-{DateTime.UtcNow:yyyyMMdd-HHmmss}";

        IReadOnlyList<Order> orders = _options.BatchSize > 0
            ? [.. SampleOrders.All.Take(_options.BatchSize)]
            : SampleOrders.All;

        using IDisposable? batchScope = logger.Batch(batchId, orders.Count);

        long started = Stopwatch.GetTimestamp();
        logger.BatchStarting(batchId, orders.Count);

        Dictionary<OrderStatus, int> tally = [];

        foreach (Order order in orders)
        {
            if (stoppingToken.IsCancellationRequested)
            {
                logger.ShutdownSignalReceived("cancellation-token");
                break;
            }

            OrderOutcome outcome = await processor
                .ProcessAsync(order, batchId, stoppingToken)
                .ConfigureAwait(false);

            tally[outcome.Status] = tally.GetValueOrDefault(outcome.Status) + 1;

            if (_options.DelayBetweenOrdersMs > 0)
            {
                await Task.Delay(_options.DelayBetweenOrdersMs, stoppingToken).ConfigureAwait(false);
            }
        }

        logger.BatchCompleted(
            batchId,
            (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
            tally.GetValueOrDefault(OrderStatus.Completed),
            tally.GetValueOrDefault(OrderStatus.Rejected),
            tally.GetValueOrDefault(OrderStatus.Backordered),
            tally.GetValueOrDefault(OrderStatus.PaymentDeclined),
            tally.GetValueOrDefault(OrderStatus.Failed));

        lifetime.StopApplication();
    }
}
