namespace OrderFlow.Diagnostics;

/// <summary>
/// Payment authorization logs.
/// </summary>
/// <remarks>
/// Collects the trickier generator features: dynamic log levels, format specifiers, a generic log
/// method, and a second <see cref="Exception"/> that is logged as structured state.
/// </remarks>
public static partial class PaymentLog
{
    [LoggerMessage(
        EventId = LogEvents.Payment.AuthorizationStarted,
        EventName = nameof(AuthorizationStarted),
        Level = LogLevel.Information,
        Message = "Authorizing {Amount:F2} {Currency} for order {OrderId} via {Gateway} (card {MaskedCard}, risk {RiskScore:P1})")]
    public static partial void AuthorizationStarted(
        this ILogger logger,
        decimal amount,
        string currency,
        string orderId,
        string gateway,
        string maskedCard,
        double riskScore);

    [LoggerMessage(
        EventId = LogEvents.Payment.IdempotencyKeyIssued,
        EventName = nameof(IdempotencyKeyIssued),
        Level = LogLevel.Debug,
        Message = "Idempotency key {IdempotencyKey} issued for order {OrderId} (ttl {TtlSeconds}s)")]
    public static partial void IdempotencyKeyIssued(
        this ILogger logger,
        string idempotencyKey,
        string orderId,
        int ttlSeconds);

    /// <summary>
    /// No <c>Level</c> in the attribute: the caller decides, so a first attempt can log at
    /// Information while a retry of the same event logs at Warning under the same event id.
    /// </summary>
    [LoggerMessage(
        EventId = LogEvents.Payment.AuthorizationAttemptCompleted,
        EventName = nameof(AuthorizationAttemptCompleted),
        Message = "Authorization attempt {Attempt}/{MaxAttempts} for order {OrderId} returned {Outcome} in {ElapsedMs} ms")]
    public static partial void AuthorizationAttemptCompleted(
        this ILogger logger,
        LogLevel level,
        int attempt,
        int maxAttempts,
        string orderId,
        string outcome,
        long elapsedMs);

    [LoggerMessage(
        EventId = LogEvents.Payment.TransientGatewayFailure,
        EventName = nameof(TransientGatewayFailure),
        Level = LogLevel.Warning,
        Message = "Transient gateway failure on attempt {Attempt} for order {OrderId} (gateway {Gateway}, http {StatusCode})")]
    public static partial void TransientGatewayFailure(
        this ILogger logger,
        Exception exception,
        int attempt,
        string orderId,
        string gateway,
        int statusCode);

    [LoggerMessage(
        EventId = LogEvents.Payment.RetryScheduled,
        EventName = nameof(RetryScheduled),
        Level = LogLevel.Information,
        Message = "Retry {Attempt} for order {OrderId} scheduled in {DelayMs} ms (backoff {Strategy}, jitter {JitterMs} ms)")]
    public static partial void RetryScheduled(
        this ILogger logger,
        int attempt,
        string orderId,
        int delayMs,
        string strategy,
        int jitterMs);

    [LoggerMessage(
        EventId = LogEvents.Payment.PaymentApproved,
        EventName = nameof(PaymentApproved),
        Level = LogLevel.Information,
        Message = "Payment approved for order {OrderId}: auth {AuthorizationCode}, {Amount:F2} {Currency}, captured {Captured}, attempts {Attempts}")]
    public static partial void PaymentApproved(
        this ILogger logger,
        string orderId,
        string authorizationCode,
        decimal amount,
        string currency,
        bool captured,
        int attempts);

    [LoggerMessage(
        EventId = LogEvents.Payment.PaymentDeclined,
        Level = LogLevel.Error,
        EventName = "PaymentDeclinedByIssuer",
        Message = "Payment declined for order {OrderId}: code {DeclineCode}, reason {Reason}, retryable {IsRetryable}")]
    public static partial void PaymentDeclined(
        this ILogger logger,
        string orderId,
        string declineCode,
        string reason,
        bool isRetryable);

    /// <summary>
    /// Scientific-notation format specifier, mirroring the <c>{Value:E}</c> sample in the docs.
    /// </summary>
    [LoggerMessage(
        EventId = LogEvents.Payment.GatewayLatencyProbe,
        EventName = nameof(GatewayLatencyProbe),
        Level = LogLevel.Trace,
        Message = "Gateway {Gateway} latency probe {Probe}: {Seconds:E} s (p99 budget {BudgetSeconds:E} s)")]
    public static partial void GatewayLatencyProbe(
        this ILogger logger,
        string gateway,
        string probe,
        double seconds,
        double budgetSeconds);

    /// <summary>
    /// The first <see cref="Exception"/> is the logged exception; any further exception parameters
    /// are ordinary template arguments, which is how the primary failure and the fallback failure
    /// can both be captured under one event id.
    /// </summary>
    [LoggerMessage(
        EventId = LogEvents.Payment.CircuitBreakerOpened,
        EventName = nameof(CircuitBreakerOpened),
        Level = LogLevel.Critical,
        Message = "Circuit breaker opened for gateway {Gateway} after {Failures} consecutive failures; order {OrderId} abandoned. Fallback gateway also failed: {FallbackError}")]
    public static partial void CircuitBreakerOpened(
        this ILogger logger,
        Exception exception,
        string gateway,
        int failures,
        string orderId,
        Exception fallbackError);
}
