namespace OrderFlow.Diagnostics;

/// <summary>
/// Order intake and validation logs.
/// </summary>
/// <remarks>
/// Demonstrates the non-static shape: the generated methods read the logger from the
/// <see cref="ILogger"/> field in this class, so the call sites pass no logger at all.
/// </remarks>
/// <remarks>Creates the log facade over <paramref name="logger"/>.</remarks>
public sealed partial class IntakeLog(ILogger logger)
{
    [LoggerMessage(
        EventId = LogEvents.Intake.OrderReceived,
        EventName = nameof(OrderReceived),
        Level = LogLevel.Information,
        Message = "Order {OrderId} received from customer {CustomerId}: {LineCount} lines, total {Total:F2} {Currency}, payment {PaymentMethod}")]
    public partial void OrderReceived(
        string orderId,
        string customerId,
        int lineCount,
        decimal total,
        string currency,
        string paymentMethod);

    [LoggerMessage(
        EventId = LogEvents.Intake.ValidationStarted,
        EventName = nameof(ValidationStarted),
        Level = LogLevel.Debug,
        Message = "Validation started for order {OrderId} against ruleset {RuleSet} ({RuleCount} rules)")]
    public partial void ValidationStarted(string orderId, string ruleSet, int ruleCount);

    [LoggerMessage(
        EventId = LogEvents.Intake.FieldChecked,
        EventName = nameof(FieldChecked),
        Level = LogLevel.Trace,
        Message = "Rule {Rule} checked field {Field} of order {OrderId}: {Verdict}")]
    public partial void FieldChecked(string rule, string field, string orderId, string verdict);

    [LoggerMessage(
        EventId = LogEvents.Intake.ValidationIssueFound,
        EventName = nameof(ValidationIssueFound),
        Level = LogLevel.Warning,
        Message = "Validation issue {Code} on order {OrderId}, field {Field}: {Detail}")]
    public partial void ValidationIssueFound(string code, string orderId, string field, string detail);

    /// <summary>
    /// Uses <c>EventName</c> so structured sinks surface a stable name next to the numeric id,
    /// independent of the method name.
    /// </summary>
    [LoggerMessage(
        EventId = LogEvents.Intake.OrderRejected,
        Level = LogLevel.Warning,
        EventName = "OrderRejectedByValidation",
        Message = "Order {OrderId} rejected with {IssueCount} issues: {Codes}")]
    public partial void OrderRejected(string orderId, int issueCount, string codes);

    [LoggerMessage(
        EventId = LogEvents.Intake.ValidationSucceeded,
        EventName = nameof(ValidationSucceeded),
        Level = LogLevel.Information,
        Message = "Order {OrderId} passed validation")]
    public partial void ValidationSucceeded(string orderId);

    [LoggerMessage(
        EventId = LogEvents.Intake.ValidationCompleted,
        EventName = nameof(ValidationCompleted),
        Level = LogLevel.Debug,
        Message = "Validation of order {OrderId} completed in {ElapsedMs} ms ({RulesEvaluated} rules evaluated, {IssueCount} issues)")]
    public partial void ValidationCompleted(string orderId, double elapsedMs, int rulesEvaluated, int issueCount);

    /// <summary>
    /// The log level comes from the caller instead of the attribute: omitting <c>Level</c> and
    /// taking a <see cref="LogLevel"/> parameter enables a dynamic level per call.
    /// </summary>
    [LoggerMessage(
        EventId = LogEvents.Intake.HighValueOrderFlagged,
        EventName = nameof(HighValueOrderFlagged),
        Message = "Order {OrderId} flagged as high value: {Total:F2} {Currency} exceeds the {Threshold:F2} review threshold")]
    public partial void HighValueOrderFlagged(
        LogLevel level,
        string orderId,
        decimal total,
        string currency,
        decimal threshold);
}
