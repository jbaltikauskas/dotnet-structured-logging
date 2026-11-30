namespace OrderFlow.Diagnostics;

/// <summary>
/// Central registry of every event id this application can emit.
/// </summary>
/// <remarks>
/// <para>
/// <c>LoggerMessageAttribute.EventId</c> requires a compile-time constant, so every id lives here
/// as a <see langword="const"/> and is referenced symbolically from the log definitions. That gives
/// one authoritative place to answer "what is event 4004?".
/// </para>
/// <para>
/// Do not rely on the compiler to catch a reused id: with generator 11.0.15 (the
/// Microsoft.Extensions.Logging.Abstractions 11.0.0 package) several methods sharing one
/// <c>EventId</c> compile without any SYSLIB1006 warning. <see cref="LogEventCatalog"/> rejects
/// duplicate constants at startup, but two methods that reference the same constant are not
/// detected; see docs/04-event-ids-and-naming.md for the limitation and a reflection-based fix.
/// </para>
/// <para>Ranges are reserved per subsystem so ids stay greppable in a production log store:</para>
/// <list type="table">
///   <item><term>1000-1099</term><description>Application and host lifecycle</description></item>
///   <item><term>2000-2099</term><description>Order intake and validation</description></item>
///   <item><term>3000-3099</term><description>Inventory and reservations</description></item>
///   <item><term>4000-4099</term><description>Payment authorization</description></item>
///   <item><term>5000-5099</term><description>Shipping and fulfilment</description></item>
///   <item><term>6000-6099</term><description>Pipeline orchestration</description></item>
///   <item><term>9000-9099</term><description>Self-diagnostics and audit</description></item>
/// </list>
/// </remarks>
public static class LogEvents
{
    /// <summary>Application and host lifecycle events (1000-1099).</summary>
    public static class Lifecycle
    {
        public const int AppStarting = 1000;
        public const int ConfigurationResolved = 1001;
        public const int LoggingPipelineConfigured = 1002;
        public const int ApplicationReady = 1003;
        public const int BatchStarting = 1004;
        public const int BatchCompleted = 1005;
        public const int ApplicationStopping = 1006;
        public const int ApplicationStopped = 1007;
        public const int ShutdownSignalReceived = 1008;
        public const int UnhandledExceptionObserved = 1009;
        public const int UnobservedTaskException = 1010;
    }

    /// <summary>Order intake and validation events (2000-2099).</summary>
    public static class Intake
    {
        public const int OrderReceived = 2000;
        public const int ValidationStarted = 2001;
        public const int FieldChecked = 2002;
        public const int ValidationIssueFound = 2003;
        public const int OrderRejected = 2004;
        public const int ValidationSucceeded = 2005;
        public const int ValidationCompleted = 2006;
        public const int HighValueOrderFlagged = 2007;
    }

    /// <summary>Inventory and reservation events (3000-3099).</summary>
    public static class Inventory
    {
        public const int StockLookupStarted = 3000;
        public const int StockLevelResolved = 3001;
        public const int ReservationCreated = 3002;
        public const int InsufficientStock = 3003;
        public const int BackorderCreated = 3004;
        public const int ReservationReleased = 3005;
        public const int ReservationReleaseFailed = 3006;
        public const int WarehouseRoutingDecided = 3007;
    }

    /// <summary>Payment authorization events (4000-4099).</summary>
    public static class Payment
    {
        public const int AuthorizationStarted = 4000;
        public const int AuthorizationAttemptCompleted = 4001;
        public const int TransientGatewayFailure = 4002;
        public const int PaymentApproved = 4003;
        public const int PaymentDeclined = 4004;
        public const int GatewayLatencyProbe = 4005;
        public const int RetryScheduled = 4006;
        public const int CircuitBreakerOpened = 4007;
        public const int IdempotencyKeyIssued = 4008;
    }

    /// <summary>Shipping and fulfilment events (5000-5099).</summary>
    public static class Shipping
    {
        public const int AddressNormalized = 5000;
        public const int CarrierSelected = 5001;
        public const int LabelGenerated = 5002;
        public const int ShipmentDispatched = 5003;
        public const int DeliveryEstimated = 5004;
    }

    /// <summary>Pipeline orchestration events (6000-6099).</summary>
    public static class Pipeline
    {
        public const int StageEntered = 6000;
        public const int StageCompleted = 6001;
        public const int OrderCompleted = 6002;
        public const int OrderOutcomeRecorded = 6003;
        public const int PipelineAborted = 6004;
        public const int CompensationFailed = 6005;
        public const int UnexpectedPipelineError = 6006;
        public const int SnapshotCaptured = 6007;
        public const int StagesSkipped = 6008;
    }

    /// <summary>Self-diagnostics and audit events (9000-9099).</summary>
    public static class Audit
    {
        public const int AuditSinkInitialized = 9000;
        public const int AuditReportStarted = 9001;
        public const int AuditRow = 9002;
        public const int TimingProbe = 9003;
        public const int AuditReportCompleted = 9004;
        public const int EventIdCatalogVerified = 9005;
        public const int EventIdCatalogMismatch = 9006;
    }
}
