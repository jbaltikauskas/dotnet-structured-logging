namespace OrderFlow.Infrastructure;

/// <summary>Strongly typed application settings, bound from the <c>OrderFlow</c> config section.</summary>
public sealed class OrderFlowOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "OrderFlow";

    /// <summary>How many of the sample orders to process (0 means all).</summary>
    [Range(0, 100)]
    public int BatchSize { get; init; }

    /// <summary>Seed for the simulated latency generator, so runs are reproducible.</summary>
    public int Seed { get; init; } = 20261121;

    /// <summary>Order total above which an order is flagged for manual review.</summary>
    [Range(0, double.MaxValue)]
    public decimal HighValueThreshold { get; init; } = 5_000m;

    /// <summary>Maximum payment authorization attempts before the circuit breaker opens.</summary>
    [Range(1, 10)]
    public int MaxPaymentAttempts { get; init; } = 3;

    /// <summary>Console formatter to use: <c>simple</c> or <c>json</c>.</summary>
    public string Formatter { get; init; } = "simple";

    /// <summary>Whether to print the event id audit report when the batch finishes.</summary>
    public bool EmitAuditReport { get; init; } = true;

    /// <summary>Delay between orders, purely so the console output is readable.</summary>
    [Range(0, 5_000)]
    public int DelayBetweenOrdersMs { get; init; } = 40;
}
