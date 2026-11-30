namespace OrderFlow.Diagnostics;

/// <summary>
/// Logger scope helpers. Scopes carry the ambient identifiers (batch, order, stage) so individual
/// log messages do not have to repeat them, and every provider sees them as structured state.
/// </summary>
public static class LogScopes
{
    /// <summary>Scope covering a whole batch run.</summary>
    public static IDisposable? Batch(this ILogger logger, string batchId, int orderCount) =>
        logger.BeginScope(new StructuredScope(
            new KeyValuePair<string, object>("BatchId", batchId),
            new KeyValuePair<string, object>("BatchSize", orderCount)));

    /// <summary>Scope covering the processing of one order.</summary>
    public static IDisposable? Order(
        this ILogger logger,
        string orderId,
        string customerId,
        string correlationId) =>
        logger.BeginScope(new StructuredScope(
            new KeyValuePair<string, object>("OrderId", orderId),
            new KeyValuePair<string, object>("CustomerId", customerId),
            new KeyValuePair<string, object>("CorrelationId", correlationId)));

    /// <summary>Scope covering one pipeline stage.</summary>
    public static IDisposable? Stage(this ILogger logger, string stage, int stageIndex) =>
        logger.BeginScope(new StructuredScope(
            new KeyValuePair<string, object>("Stage", stage),
            new KeyValuePair<string, object>("StageIndex", stageIndex)));

    /// <summary>Scope covering one outbound gateway call attempt.</summary>
    public static IDisposable? Attempt(this ILogger logger, string gateway, int attempt) =>
        logger.BeginScope(new StructuredScope(
            new KeyValuePair<string, object>("Gateway", gateway),
            new KeyValuePair<string, object>("Attempt", attempt)));
}
