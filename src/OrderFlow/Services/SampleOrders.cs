// ReSharper disable StringLiteralTypo
namespace OrderFlow.Services;

/// <summary>
/// The batch the demo processes. Each order is shaped to drive a different path through the
/// pipeline, so one run exercises every log level and every declared event id it can reach.
/// </summary>
public static class SampleOrders
{
    private static readonly Address Vilnius = new("Gedimino pr. 9", "Vilnius", "VL", "01103", "LT");
    private static readonly Address Newark = new("44 Market St", "Newark", "NJ", "07102", "US");
    private static readonly Address Berlin = new("Torstrasse 1", "Berlin", "BE", "10119", "DE");

    /// <summary>Returns the sample batch.</summary>
    public static IReadOnlyList<Order> All { get; } =
    [
        // 1. Clean happy path.
        new()
        {
            OrderId = "ORD-1001",
            CustomerId = "CUST-4417",
            CustomerEmail = "ruta@example.com",
            ShipTo = Vilnius,
            Currency = "EUR",
            Payment = PaymentMethod.Card,
            MaskedCard = "****-****-****-4242",
            Lines =
            [
                new OrderLine("SKU-KEY-1", "Mechanical keyboard", 2, 49.99m),
                new OrderLine("SKU-CAB-3", "USB-C cable 2m", 1, 19.99m),
            ],
        },

        // 2. Fails validation on three rules at once.
        new()
        {
            OrderId = "ORD-1002",
            CustomerId = "CUST-9001",
            CustomerEmail = "not-an-email",
            ShipTo = new Address("Unknown", string.Empty, "??", string.Empty, "DE"),
            Currency = "EURO",
            Payment = PaymentMethod.Card,
            Lines =
            [
                new OrderLine("SKU-HUB-2", "USB hub", 0, 0m),
            ],
        },

        // 3. Not enough stock: ends as a backorder.
        new()
        {
            OrderId = "ORD-1003",
            CustomerId = "CUST-2210",
            CustomerEmail = "tomas@example.com",
            ShipTo = Vilnius,
            Currency = "EUR",
            Payment = PaymentMethod.Card,
            MaskedCard = "****-****-****-1881",
            Lines =
            [
                new OrderLine("SKU-RARE-9", "Limited edition deck", 12, 129.00m),
            ],
        },

        // 4. Two transient gateway timeouts, then approved on the third attempt.
        new()
        {
            OrderId = "ORD-1004",
            CustomerId = "CUST-7788",
            CustomerEmail = "ana@example.com",
            ShipTo = Berlin,
            Currency = "EUR",
            Payment = PaymentMethod.Card,
            MaskedCard = "****-****-****-0099",
            Lines =
            [
                new OrderLine("SKU-HUB-2", "USB hub", 3, 89.00m),
            ],
            Simulation = new SimulationProfile(TransientPaymentFailures: 2),
        },

        // 5. Voucher balance declines: reservation is compensated successfully.
        new()
        {
            OrderId = "ORD-1005",
            CustomerId = "CUST-3030",
            CustomerEmail = "lukas@example.com",
            ShipTo = Vilnius,
            Currency = "EUR",
            Payment = PaymentMethod.Voucher,
            Lines =
            [
                new OrderLine("SKU-VCH-5", "Gift bundle", 1, 75.00m),
            ],
            Simulation = new SimulationProfile(DeclinePayment: true),
        },

        // 6. High value, carrier API blows up, and the compensating release fails too.
        new()
        {
            OrderId = "ORD-1006",
            CustomerId = "CUST-5150",
            CustomerEmail = "vip@example.com",
            ShipTo = Newark,
            Currency = "USD",
            Payment = PaymentMethod.Card,
            MaskedCard = "****-****-****-7777",
            Lines =
            [
                new OrderLine("SKU-LUX-7", "Studio monitor", 8, 1_999.00m),
            ],
            Simulation = new SimulationProfile(ShippingThrows: true, CompensationThrows: true),
        },

        // 7. Gateway down on every attempt: circuit breaker opens.
        new()
        {
            OrderId = "ORD-1007",
            CustomerId = "CUST-6464",
            CustomerEmail = "dana@example.com",
            ShipTo = Newark,
            Currency = "USD",
            Payment = PaymentMethod.BankTransfer,
            Lines =
            [
                new OrderLine("SKU-HUB-2", "USB hub", 3, 89.00m),
            ],
            Simulation = new SimulationProfile(GatewayDown: true),
        },
    ];
}
