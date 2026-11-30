namespace OrderFlow.Diagnostics;

/// <summary>
/// Pipeline orchestration logs.
/// </summary>
public static partial class PipelineLog
{
    [LoggerMessage(
        EventId = LogEvents.Pipeline.StageEntered,
        EventName = nameof(StageEntered),
        Level = LogLevel.Debug,
        Message = "-> stage {Stage} ({StageIndex}/{StageCount}) entered for order {OrderId}")]
    public static partial void StageEntered(
        this ILogger logger,
        string stage,
        int stageIndex,
        int stageCount,
        string orderId);

    [LoggerMessage(
        EventId = LogEvents.Pipeline.StageCompleted,
        EventName = nameof(StageCompleted),
        Level = LogLevel.Debug,
        Message = "<- stage {Stage} completed for order {OrderId} in {ElapsedMs} ms with {Result}")]
    public static partial void StageCompleted(
        this ILogger logger,
        string stage,
        string orderId,
        double elapsedMs,
        string result);

    [LoggerMessage(
        EventId = LogEvents.Pipeline.StagesSkipped,
        EventName = nameof(StagesSkipped),
        Level = LogLevel.Debug,
        Message = "Skipping {SkippedCount} remaining stages for order {OrderId} after {Stage}: {Reason}")]
    public static partial void StagesSkipped(
        this ILogger logger,
        int skippedCount,
        string orderId,
        string stage,
        string reason);

    [LoggerMessage(
        EventId = LogEvents.Pipeline.OrderCompleted,
        EventName = nameof(OrderCompleted),
        Level = LogLevel.Information,
        Message = "Order {OrderId} completed: status {Status}, total {Total:F2} {Currency}, tracking {TrackingNumber}, {ElapsedMs} ms")]
    public static partial void OrderCompleted(
        this ILogger logger,
        string orderId,
        string status,
        decimal total,
        string currency,
        string trackingNumber,
        double elapsedMs);

    [LoggerMessage(
        EventId = LogEvents.Pipeline.OrderOutcomeRecorded,
        EventName = nameof(OrderOutcomeRecorded),
        Message = "Outcome for order {OrderId}: {Status} - {Summary} ({ElapsedMs} ms)")]
    public static partial void OrderOutcomeRecorded(
        this ILogger logger,
        LogLevel level,
        string orderId,
        string status,
        string summary,
        double elapsedMs);

    [LoggerMessage(
        EventId = LogEvents.Pipeline.PipelineAborted,
        EventName = nameof(PipelineAborted),
        Level = LogLevel.Warning,
        Message = "Pipeline aborted for order {OrderId} at stage {Stage}: {Reason}")]
    public static partial void PipelineAborted(
        this ILogger logger,
        string orderId,
        string stage,
        string reason);

    /// <summary>
    /// Two exceptions under one event id: the first is attached as the log exception, the second is
    /// a template argument describing why the compensating action also failed.
    /// </summary>
    [LoggerMessage(
        EventId = LogEvents.Pipeline.CompensationFailed,
        EventName = nameof(CompensationFailed),
        Level = LogLevel.Error,
        Message = "Compensation for order {OrderId} at stage {Stage} failed; manual intervention required. Compensation error: {CompensationError}")]
    public static partial void CompensationFailed(
        this ILogger logger,
        Exception exception,
        string orderId,
        string stage,
        Exception compensationError);

    [LoggerMessage(
        EventId = LogEvents.Pipeline.UnexpectedPipelineError,
        EventName = nameof(UnexpectedPipelineError),
        Level = LogLevel.Critical,
        Message = "Unexpected error in stage {Stage} for order {OrderId}; pipeline integrity for batch {BatchId} is in doubt")]
    public static partial void UnexpectedPipelineError(
        this ILogger logger,
        Exception exception,
        string stage,
        string orderId,
        string batchId);

    /// <summary>
    /// Strongly typed entry point for diagnostic snapshots.
    /// </summary>
    /// <remarks>
    /// The generator rejects generic logging methods with SYSLIB1011, so the generated method takes
    /// the payload as <see cref="object"/> and this thin generic wrapper keeps the call site typed.
    /// The level check happens here as well, so nothing is boxed while Trace is off.
    /// </remarks>
    /// <typeparam name="TSnapshot">Type of the diagnostic payload.</typeparam>
    public static void SnapshotCaptured<TSnapshot>(
        this ILogger logger,
        string typeName,
        string orderId,
        TSnapshot snapshot)
    {
        if (!logger.IsEnabled(LogLevel.Trace))
        {
            return;
        }

        SnapshotCapturedCore(logger, typeName, orderId, snapshot is null ? "<null>" : snapshot);
    }

    [LoggerMessage(
        EventId = LogEvents.Pipeline.SnapshotCaptured,
        Level = LogLevel.Trace,
        EventName = "SnapshotCaptured",
        Message = "Snapshot of {TypeName} for order {OrderId}: {Snapshot}")]
    private static partial void SnapshotCapturedCore(
        ILogger logger,
        string typeName,
        string orderId,
        object snapshot);
}
