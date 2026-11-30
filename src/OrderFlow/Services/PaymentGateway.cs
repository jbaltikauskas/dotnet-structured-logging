namespace OrderFlow.Services;

/// <summary>Authorizes payments with retry and a circuit breaker.</summary>
public interface IPaymentGateway
{
    /// <summary>Authorizes the total of <paramref name="order"/>.</summary>
    Task<PaymentResult> AuthorizeAsync(Order order, CancellationToken cancellationToken);
}

/// <inheritdoc cref="IPaymentGateway" />
public sealed class PaymentGateway(
    ILogger<PaymentGateway> logger,
    IOptions<OrderFlowOptions> options,
    IJitterSource jitter) : IPaymentGateway
{
    private const string PrimaryGateway = "pay-primary";
    private const string FallbackGateway = "pay-fallback";
    private const double LatencyBudgetSeconds = 0.75;

    private readonly OrderFlowOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<PaymentResult> AuthorizeAsync(Order order, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);

        int maxAttempts = _options.MaxPaymentAttempts;
        string idempotencyKey = $"idem-{order.OrderId}-{order.Total:F2}";

        logger.IdempotencyKeyIssued(idempotencyKey, order.OrderId, ttlSeconds: 86_400);

        logger.AuthorizationStarted(
            order.Total,
            order.Currency,
            order.OrderId,
            PrimaryGateway,
            order.MaskedCard,
            RiskScore(order));

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using IDisposable? attemptScope = logger.Attempt(PrimaryGateway, attempt);

            long started = Stopwatch.GetTimestamp();
            double latencySeconds = jitter.NextDouble(0.08, 0.95);

            logger.GatewayLatencyProbe(PrimaryGateway, $"auth-{attempt}", latencySeconds, LatencyBudgetSeconds);

            await Task.Delay(jitter.Next(5, 25), cancellationToken).ConfigureAwait(false);

            long elapsedMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;

            if (ShouldFailTransiently(order, attempt))
            {
                HandleTransientFailure(order, attempt, maxAttempts, elapsedMs);

                if (attempt < maxAttempts)
                {
                    await BackoffAsync(order, attempt, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                return OpenCircuit(order, maxAttempts);
            }

            return order.Simulation.DeclinePayment ? Decline(order, attempt, maxAttempts, elapsedMs) : Approve(order, attempt, maxAttempts, elapsedMs);
        }

        return new PaymentResult(false, null, "Exhausted", maxAttempts, "ERR_EXHAUSTED", "Retries exhausted.");
    }

    private static bool ShouldFailTransiently(Order order, int attempt) =>
        order.Simulation.GatewayDown || attempt <= order.Simulation.TransientPaymentFailures;

    private static double RiskScore(Order order) => order.Payment switch
    {
        PaymentMethod.Card => 0.041,
        PaymentMethod.BankTransfer => 0.118,
        PaymentMethod.Voucher => 0.274,
        _ => 0.5,
    };

    private void HandleTransientFailure(Order order, int attempt, int maxAttempts, long elapsedMs)
    {
        TimeoutException failure = new(
            $"Gateway {PrimaryGateway} did not respond within 2000 ms for order {order.OrderId}.");

        logger.TransientGatewayFailure(failure, attempt, order.OrderId, PrimaryGateway, statusCode: 504);

        // Dynamic level: the first attempt is routine noise, later attempts are worth a warning.
        logger.AuthorizationAttemptCompleted(
            attempt == 1 ? LogLevel.Information : LogLevel.Warning,
            attempt,
            maxAttempts,
            order.OrderId,
            "GatewayTimeout",
            elapsedMs);
    }

    private async Task BackoffAsync(Order order, int attempt, CancellationToken cancellationToken)
    {
        int jitterMs = jitter.Next(5, 40);
        int delayMs = ((int)Math.Pow(2, attempt) * 25) + jitterMs;

        logger.RetryScheduled(attempt + 1, order.OrderId, delayMs, "exponential", jitterMs);

        await Task.Delay(Math.Min(delayMs, 120), cancellationToken).ConfigureAwait(false);
    }

    private PaymentResult Approve(Order order, int attempt, int maxAttempts, long elapsedMs)
    {
        string authorizationCode = $"AUTH-{order.OrderId[^4..]}{attempt}{(int)(order.Total * 100) % 97:D2}";

        logger.AuthorizationAttemptCompleted(
            LogLevel.Information,
            attempt,
            maxAttempts,
            order.OrderId,
            "Approved",
            elapsedMs);

        logger.PaymentApproved(
            order.OrderId,
            authorizationCode,
            order.Total,
            order.Currency,
            captured: true,
            attempts: attempt);

        return new PaymentResult(true, authorizationCode, "Approved", attempt);
    }

    private PaymentResult Decline(Order order, int attempt, int maxAttempts, long elapsedMs)
    {
        const string declineCode = "51";
        const string reason = "insufficient voucher balance";

        logger.AuthorizationAttemptCompleted(
            LogLevel.Warning,
            attempt,
            maxAttempts,
            order.OrderId,
            "Declined",
            elapsedMs);

        logger.PaymentDeclined(order.OrderId, declineCode, reason, isRetryable: false);

        return new PaymentResult(false, null, "Declined", attempt, declineCode, reason);
    }

    private PaymentResult OpenCircuit(Order order, int maxAttempts)
    {
        TimeoutException primaryFailure = new(
            $"Gateway {PrimaryGateway} failed {maxAttempts} consecutive times for order {order.OrderId}.");

        InvalidOperationException fallbackFailure = new(
            $"Fallback gateway {FallbackGateway} rejected the handover: no routing profile for {order.Currency}.");

        // Two exceptions under one event id: the first is attached to the record, the second is
        // structured state describing why the fallback could not save the transaction.
        logger.CircuitBreakerOpened(
            primaryFailure,
            PrimaryGateway,
            maxAttempts,
            order.OrderId,
            fallbackFailure);

        return new PaymentResult(
            false,
            null,
            "GatewayUnavailable",
            maxAttempts,
            "ERR_CIRCUIT_OPEN",
            "Primary and fallback gateways are unavailable.");
    }
}
