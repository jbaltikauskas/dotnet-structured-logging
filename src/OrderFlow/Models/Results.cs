namespace OrderFlow.Models;

/// <summary>Terminal state of an order after the pipeline ran.</summary>
public enum OrderStatus
{
    /// <summary>Paid and dispatched.</summary>
    Completed,

    /// <summary>Failed validation and never entered fulfilment.</summary>
    Rejected,

    /// <summary>Accepted but waiting on stock.</summary>
    Backordered,

    /// <summary>The issuer or voucher balance refused the payment.</summary>
    PaymentDeclined,

    /// <summary>An unexpected error aborted the pipeline.</summary>
    Failed,
}

/// <summary>A single validation problem.</summary>
public sealed record ValidationIssue(string Rule, string Field, string Code, string Detail);

/// <summary>Outcome of validating an order.</summary>
public sealed record ValidationResult(IReadOnlyList<ValidationIssue> Issues, int RulesEvaluated)
{
    /// <summary>True when no issues were found.</summary>
    public bool IsValid => Issues.Count == 0;

    /// <summary>Comma-separated issue codes, for a single log field.</summary>
    public string Codes => string.Join(",", Issues.Select(static issue => issue.Code));
}

/// <summary>Outcome of reserving stock.</summary>
public sealed record ReservationResult(
    bool IsReserved,
    string? ReservationId,
    int UnitsReserved,
    string Warehouse,
    string? BackorderId = null,
    string? ShortSku = null)
{
    /// <summary>True when part of the order is waiting on restock.</summary>
    public bool IsBackordered => BackorderId is not null;
}

/// <summary>Outcome of a payment authorization.</summary>
public sealed record PaymentResult(
    bool IsApproved,
    string? AuthorizationCode,
    string Outcome,
    int Attempts,
    string? DeclineCode = null,
    string? DeclineReason = null);

/// <summary>Outcome of handing the parcel to a carrier.</summary>
public sealed record ShipmentResult(
    string TrackingNumber,
    string Carrier,
    string Service,
    DateTimeOffset EstimatedDelivery,
    int TransitDays);

/// <summary>What the pipeline decided about one order.</summary>
public sealed record OrderOutcome(
    string OrderId,
    OrderStatus Status,
    string Summary,
    double ElapsedMs,
    string? TrackingNumber = null);
