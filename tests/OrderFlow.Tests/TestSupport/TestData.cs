namespace OrderFlow.Tests.TestSupport;

/// <summary>Scenario data shared by the tests; reuses the application's own sample batch.</summary>
internal static class TestData
{
    /// <summary>The batch id passed to the pipeline in every test.</summary>
    public const string BatchId = "BATCH-TEST";

    /// <summary>Returns the sample order with <paramref name="orderId"/>.</summary>
    public static Order Order(string orderId) =>
        SampleOrders.All.Single(order => order.OrderId == orderId);

    /// <summary>Returns the happy-path order shipped to <paramref name="country"/>.</summary>
    public static Order ShippedTo(string country) =>
        Order("ORD-1001") with { ShipTo = new Address("1 Test St", "Testville", "TS", "00001", country) };

    /// <summary>Wraps <paramref name="options"/>, or the defaults, the way the host would.</summary>
    public static IOptions<OrderFlowOptions> Options(OrderFlowOptions? options = null) =>
        Microsoft.Extensions.Options.Options.Create(options ?? new OrderFlowOptions());
}
