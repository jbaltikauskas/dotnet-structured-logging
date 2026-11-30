namespace OrderFlow.Functions.Diagnostics;

/// <summary>
/// Source-generated log methods for the Functions sample, in the same style as the console app's
/// <c>PaymentLog</c>. Event ids live in <see cref="FunctionsLogEvents"/>.
/// </summary>
public static partial class FunctionsLog
{
    /// <summary>An exception reached the AppDomain without being caught.</summary>
    [LoggerMessage(
        EventId = FunctionsLogEvents.UnhandledExceptionObserved,
        EventName = nameof(UnhandledExceptionObserved),
        Level = LogLevel.Critical,
        Message = "Unhandled exception observed by {Source}; process terminating: {IsTerminating}")]
    public static partial void UnhandledExceptionObserved(
        this ILogger logger,
        Exception exception,
        string source,
        bool isTerminating);

    /// <summary>A faulted task was garbage-collected without its exception being observed.</summary>
    [LoggerMessage(
        EventId = FunctionsLogEvents.UnobservedTaskException,
        EventName = nameof(UnobservedTaskException),
        Level = LogLevel.Error,
        Message = "Unobserved task exception")]
    public static partial void UnobservedTaskException(this ILogger logger, Exception exception);

    /// <summary>The worker threw while building or starting the host.</summary>
    [LoggerMessage(
        EventId = FunctionsLogEvents.WorkerStartupFailed,
        EventName = nameof(WorkerStartupFailed),
        Level = LogLevel.Critical,
        Message = "Worker failed to start")]
    public static partial void WorkerStartupFailed(this ILogger logger, Exception exception);

    /// <summary>An order request reached the function.</summary>
    [LoggerMessage(
        EventId = FunctionsLogEvents.OrderReceived,
        EventName = nameof(OrderReceived),
        Level = LogLevel.Information,
        Message = "Order {OrderId} received with requested outcome {Outcome}")]
    public static partial void OrderReceived(this ILogger logger, string orderId, string outcome);

    /// <summary>The order was rejected by validation.</summary>
    [LoggerMessage(
        EventId = FunctionsLogEvents.OrderRejected,
        EventName = nameof(OrderRejected),
        Level = LogLevel.Error,
        Message = "Order {OrderId} rejected: {Reason}")]
    public static partial void OrderRejected(this ILogger logger, string orderId, string reason);

    /// <summary>The payment gateway is unavailable; the order cannot be processed.</summary>
    [LoggerMessage(
        EventId = FunctionsLogEvents.PaymentGatewayDown,
        EventName = nameof(PaymentGatewayDown),
        Level = LogLevel.Critical,
        Message = "Payment gateway {Gateway} unavailable; order {OrderId} abandoned")]
    public static partial void PaymentGatewayDown(
        this ILogger logger,
        Exception exception,
        string gateway,
        string orderId);
}
