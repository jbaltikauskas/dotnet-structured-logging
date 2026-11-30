namespace OrderFlow.Models;

/// <summary>How the customer pays.</summary>
public enum PaymentMethod
{
    /// <summary>Card payment through the primary gateway.</summary>
    Card,

    /// <summary>Bank transfer, authorized optimistically.</summary>
    BankTransfer,

    /// <summary>Prepaid voucher balance.</summary>
    Voucher,
}

/// <summary>A postal address.</summary>
public sealed record Address(
    string Line1,
    string City,
    string Province,
    string PostalCode,
    string Country);

/// <summary>A single order line.</summary>
public sealed record OrderLine(string Sku, string Description, int Quantity, decimal UnitPrice)
{
    /// <summary>Extended price for the line.</summary>
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>
/// Deterministic fault injection for the demo run. Real code would not carry this on the order; it
/// exists so every log level and failure path is exercised reproducibly on each run.
/// </summary>
public sealed record SimulationProfile(
    int TransientPaymentFailures = 0,
    bool DeclinePayment = false,
    bool GatewayDown = false,
    bool ShippingThrows = false,
    bool CompensationThrows = false)
{
    /// <summary>A clean run with no injected faults.</summary>
    public static SimulationProfile None { get; } = new();
}

/// <summary>An order as received by the pipeline.</summary>
public sealed record Order
{
    /// <summary>Public order identifier.</summary>
    public required string OrderId { get; init; }

    /// <summary>Customer identifier.</summary>
    public required string CustomerId { get; init; }

    /// <summary>Customer contact address.</summary>
    public required string CustomerEmail { get; init; }

    /// <summary>Destination address.</summary>
    public required Address ShipTo { get; init; }

    /// <summary>Ordered lines.</summary>
    public required IReadOnlyList<OrderLine> Lines { get; init; }

    /// <summary>ISO currency code.</summary>
    public required string Currency { get; init; }

    /// <summary>Chosen payment method.</summary>
    public required PaymentMethod Payment { get; init; }

    /// <summary>Masked card number, for logs. Never log the full number.</summary>
    public string MaskedCard { get; init; } = "****-****-****-0000";

    /// <summary>Deterministic fault injection for this order.</summary>
    public SimulationProfile Simulation { get; init; } = SimulationProfile.None;

    /// <summary>Order total across all lines.</summary>
    public decimal Total => Lines.Sum(static line => line.LineTotal);

    /// <summary>Total number of units ordered.</summary>
    public int UnitCount => Lines.Sum(static line => line.Quantity);
}
