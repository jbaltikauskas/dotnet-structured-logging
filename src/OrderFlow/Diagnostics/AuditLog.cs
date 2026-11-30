namespace OrderFlow.Diagnostics;

/// <summary>
/// Logs about the logging pipeline itself: event id catalog checks and the end-of-run audit report.
/// </summary>
public static partial class AuditLog
{
    [LoggerMessage(
        EventId = LogEvents.Audit.AuditSinkInitialized,
        EventName = nameof(AuditSinkInitialized),
        Level = LogLevel.Debug,
        Message = "Event id audit sink initialized; tracking {RegisteredEventIds} registered event ids")]
    public static partial void AuditSinkInitialized(this ILogger logger, int registeredEventIds);

    [LoggerMessage(
        EventId = LogEvents.Audit.EventIdCatalogVerified,
        EventName = nameof(EventIdCatalogVerified),
        Level = LogLevel.Information,
        Message = "Event id catalog verified: {EventIdCount} ids across {SubsystemCount} subsystems, ranges {Ranges}")]
    public static partial void EventIdCatalogVerified(
        this ILogger logger,
        int eventIdCount,
        int subsystemCount,
        string ranges);

    [LoggerMessage(
        EventId = LogEvents.Audit.EventIdCatalogMismatch,
        EventName = nameof(EventIdCatalogMismatch),
        Level = LogLevel.Warning,
        Message = "Event id {EventId} was emitted by category {Category} but is not declared in LogEvents")]
    public static partial void EventIdCatalogMismatch(this ILogger logger, int eventId, string category);

    [LoggerMessage(
        EventId = LogEvents.Audit.AuditReportStarted,
        EventName = nameof(AuditReportStarted),
        Level = LogLevel.Information,
        Message = "Event id audit: {DistinctEventIds} distinct ids, {TotalRecords} records, {UnusedEventIds} declared ids never emitted")]
    public static partial void AuditReportStarted(
        this ILogger logger,
        int distinctEventIds,
        long totalRecords,
        int unusedEventIds);

    /// <summary>
    /// Alignment specifiers keep the audit table readable in the console formatter while the
    /// structured state still carries the raw values.
    /// </summary>
    [LoggerMessage(
        EventId = LogEvents.Audit.AuditRow,
        EventName = nameof(AuditRow),
        Level = LogLevel.Information,
        Message = "  {EmittedEventId,5} {EventName,-32} {Subsystem,-10} {Level,-11} {Count,5}  {Category}")]
    public static partial void AuditRow(
        this ILogger logger,
        int emittedEventId,
        string eventName,
        string subsystem,
        string level,
        long count,
        string category);

    [LoggerMessage(
        EventId = LogEvents.Audit.TimingProbe,
        EventName = nameof(TimingProbe),
        Level = LogLevel.Trace,
        Message = "Timing probe {Probe}: {Seconds:E} s")]
    public static partial void TimingProbe(this ILogger logger, string probe, double seconds);

    [LoggerMessage(
        EventId = LogEvents.Audit.AuditReportCompleted,
        EventName = nameof(AuditReportCompleted),
        Level = LogLevel.Information,
        Message = "Event id audit complete: {Trace} trace, {Debug} debug, {Information} information, {Warning} warning, {Error} error, {Critical} critical")]
    public static partial void AuditReportCompleted(
        this ILogger logger,
        long trace,
        long debug,
        long information,
        long warning,
        long error,
        long critical);
}
