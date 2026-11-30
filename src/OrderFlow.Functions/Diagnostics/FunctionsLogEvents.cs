namespace OrderFlow.Functions.Diagnostics;

/// <summary>
/// Event ids for <see cref="FunctionsLog"/>. Uses the 9xxx block, which the console app's catalog does not use.
/// </summary>
public static class FunctionsLogEvents
{
    /// <summary>An order request reached the function.</summary>
    public const int OrderReceived = 9000;

    /// <summary>The order was rejected by validation.</summary>
    public const int OrderRejected = 9001;

    /// <summary>The payment gateway is unavailable; the order cannot be processed.</summary>
    public const int PaymentGatewayDown = 9002;

    /// <summary>An exception reached the AppDomain without being caught (91xx: process level).</summary>
    public const int UnhandledExceptionObserved = 9100;

    /// <summary>A faulted task was garbage-collected without its exception being observed.</summary>
    public const int UnobservedTaskException = 9101;

    /// <summary>The worker threw while building or starting the host, before any function could run.</summary>
    public const int WorkerStartupFailed = 9102;
}
