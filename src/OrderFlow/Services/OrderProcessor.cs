using ValidationResult = OrderFlow.Models.ValidationResult;

namespace OrderFlow.Services;

/// <summary>Runs one order through validate, reserve, authorize and dispatch.</summary>
public sealed class OrderProcessor(
    ILogger<OrderProcessor> logger,
    IOrderValidator validator,
    IInventoryService inventory,
    IPaymentGateway payments,
    IShippingService shipping)
{
    private static readonly string[] Stages = ["validate", "reserve", "authorize", "dispatch"];

    /// <summary>Processes <paramref name="order"/> and returns its terminal outcome.</summary>
    public async Task<OrderOutcome> ProcessAsync(Order order, string batchId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);

        long started = Stopwatch.GetTimestamp();
        string correlationId = $"corr-{order.OrderId.ToLowerInvariant()}";

        using Activity? activity = Telemetry.Source.StartActivity();
        activity?.SetTag("order.id", order.OrderId);

        using IDisposable? orderScope = logger.Order(order.OrderId, order.CustomerId, correlationId);

        CaptureSnapshot(order);

        string currentStage = Stages[0];
        string? reservationId = null;

        try
        {
            ValidationResult validation = ValidateStage(order);

            if (!validation.IsValid)
            {
                logger.StagesSkipped(3, order.OrderId, currentStage, "validation failed");

                return Record(order, OrderStatus.Rejected, $"rejected ({validation.Codes})", started);
            }

            currentStage = Stages[1];
            ReservationResult reservation = ReserveStage(order);

            if (!reservation.IsReserved)
            {
                logger.StagesSkipped(2, order.OrderId, currentStage, "awaiting restock");
                logger.PipelineAborted(
                    order.OrderId,
                    currentStage,
                    $"backorder {reservation.BackorderId} created for {reservation.ShortSku}");

                return Record(order, OrderStatus.Backordered, $"backordered {reservation.ShortSku}", started);
            }

            reservationId = reservation.ReservationId;

            currentStage = Stages[2];
            PaymentResult payment = await AuthorizeStage(order, cancellationToken).ConfigureAwait(false);

            if (!payment.IsApproved)
            {
                logger.StagesSkipped(1, order.OrderId, currentStage, $"payment {payment.Outcome.ToLowerInvariant()}");
                Compensate(order, reservationId, currentStage, cause: null, reason: $"payment-{payment.Outcome}");

                OrderStatus status = payment.Outcome is "Declined"
                    ? OrderStatus.PaymentDeclined
                    : OrderStatus.Failed;

                return Record(order, status, $"{payment.Outcome}: {payment.DeclineReason}", started);
            }

            currentStage = Stages[3];
            ShipmentResult shipment = DispatchStage(order, reservationId!);

            logger.OrderCompleted(
                order.OrderId,
                nameof(OrderStatus.Completed),
                order.Total,
                order.Currency,
                shipment.TrackingNumber,
                Elapsed(started));

            return Record(
                order,
                OrderStatus.Completed,
                $"dispatched via {shipment.Carrier} ({shipment.Service})",
                started,
                shipment.TrackingNumber);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.UnexpectedPipelineError(exception, currentStage, order.OrderId, batchId);
            Compensate(order, reservationId, currentStage, exception, reason: "pipeline-failure");

            return Record(
                order,
                OrderStatus.Failed,
                $"{exception.GetType().Name} in stage {currentStage}",
                started);
        }
    }

    private ValidationResult ValidateStage(Order order)
    {
        using var timer = StageTimer.Start(logger, Stages[0], 1, Stages.Length, order.OrderId);
        ValidationResult result = validator.Validate(order);

        timer.Result = result.IsValid ? "valid" : $"invalid({result.Issues.Count})";

        return result;
    }

    private ReservationResult ReserveStage(Order order)
    {
        using var timer = StageTimer.Start(logger, Stages[1], 2, Stages.Length, order.OrderId);
        ReservationResult result = inventory.Reserve(order);

        timer.Result = result.IsReserved ? result.ReservationId! : $"backorder({result.BackorderId})";

        return result;
    }

    private async Task<PaymentResult> AuthorizeStage(Order order, CancellationToken cancellationToken)
    {
        using var timer = StageTimer.Start(logger, Stages[2], 3, Stages.Length, order.OrderId);
        PaymentResult result = await payments.AuthorizeAsync(order, cancellationToken).ConfigureAwait(false);

        timer.Result = $"{result.Outcome}({result.Attempts} attempts)";

        return result;
    }

    private ShipmentResult DispatchStage(Order order, string reservationId)
    {
        using var timer = StageTimer.Start(logger, Stages[3], 4, Stages.Length, order.OrderId);
        ShipmentResult result = shipping.Dispatch(order, reservationId);

        timer.Result = result.TrackingNumber;

        return result;
    }

    private void Compensate(Order order, string? reservationId, string stage, Exception? cause, string reason)
    {
        if (reservationId is null)
        {
            return;
        }

        try
        {
            inventory.Release(order, reservationId, reason);
        }
        catch (Exception compensationError)
        {
            Exception primary = cause ?? new InvalidOperationException(
                $"Order {order.OrderId} was aborted at stage {stage}: {reason}.");

            logger.CompensationFailed(primary, order.OrderId, stage, compensationError);
        }
    }

    /// <summary>
    /// Guarded with <see cref="ILogger.IsEnabled"/> so the snapshot is never built when Trace is
    /// off; the generated log method checks the level too, but the payload construction here is
    /// ours to avoid.
    /// </summary>
    private void CaptureSnapshot(Order order)
    {
        if (!logger.IsEnabled(LogLevel.Trace))
        {
            return;
        }

        OrderSnapshot snapshot = new();

        logger.SnapshotCaptured(nameof(Order), order.OrderId, snapshot);
    }

    private OrderOutcome Record(
        Order order,
        OrderStatus status,
        string summary,
        long started,
        string? trackingNumber = null)
    {
        double elapsedMs = Elapsed(started);

        // One event id, severity chosen from the outcome.
        LogLevel level = status switch
        {
            OrderStatus.Completed => LogLevel.Information,
            OrderStatus.Rejected or OrderStatus.Backordered => LogLevel.Warning,
            OrderStatus.PaymentDeclined => LogLevel.Error,
            _ => LogLevel.Critical,
        };

        logger.OrderOutcomeRecorded(level, order.OrderId, status.ToString(), summary, elapsedMs);

        return new OrderOutcome(order.OrderId, status, summary, elapsedMs, trackingNumber);
    }

    private static double Elapsed(long started) => Stopwatch.GetElapsedTime(started).TotalMilliseconds;

    private readonly record struct OrderSnapshot;

    /// <summary>Logs stage entry on construction and stage completion on dispose.</summary>
    private sealed class StageTimer : IDisposable
    {
        private readonly ILogger _logger;
        private readonly IDisposable? _scope;
        private readonly string _stage;
        private readonly string _orderId;
        private readonly long _started;

        private StageTimer(ILogger logger, string stage, int index, int count, string orderId)
        {
            _logger = logger;
            _stage = stage;
            _orderId = orderId;
            _scope = logger.Stage(stage, index);
            _started = Stopwatch.GetTimestamp();

            logger.StageEntered(stage, index, count, orderId);
        }

        public string Result { get; set; } = "unknown";

        public static StageTimer Start(ILogger logger, string stage, int index, int count, string orderId) =>
            new(logger, stage, index, count, orderId);

        public void Dispose()
        {
            _logger.StageCompleted(_stage, _orderId, Elapsed(_started), Result);
            _scope?.Dispose();
        }
    }
}
