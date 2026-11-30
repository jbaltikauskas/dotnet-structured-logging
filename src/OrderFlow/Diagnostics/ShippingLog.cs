namespace OrderFlow.Diagnostics;

/// <summary>
/// Shipping and fulfilment logs.
/// </summary>
/// <remarks>
/// Every parameter here is camelCase while the templates are PascalCase: the generator matches
/// placeholders to parameters case-insensitively, so the structured state keeps the nicer
/// <c>City</c>/<c>Province</c> names that downstream queries use.
/// </remarks>
public static partial class ShippingLog
{
    [LoggerMessage(
        EventId = LogEvents.Shipping.AddressNormalized,
        EventName = nameof(AddressNormalized),
        Level = LogLevel.Debug,
        Message = "Address for order {OrderId} normalized to {City}, {Province} {PostalCode} ({Country}) with confidence {Confidence:P0}")]
    public static partial void AddressNormalized(
        this ILogger logger,
        string orderId,
        string city,
        string province,
        string postalCode,
        string country,
        double confidence);

    [LoggerMessage(
        EventId = LogEvents.Shipping.CarrierSelected,
        EventName = nameof(CarrierSelected),
        Level = LogLevel.Debug,
        Message = "Carrier {Carrier} selected for order {OrderId}: service {Service}, quote {Quote:F2} {Currency}, transit {TransitDays} days")]
    public static partial void CarrierSelected(
        this ILogger logger,
        string carrier,
        string orderId,
        string service,
        decimal quote,
        string currency,
        int transitDays);

    [LoggerMessage(
        EventId = LogEvents.Shipping.LabelGenerated,
        EventName = nameof(LabelGenerated),
        Level = LogLevel.Debug,
        Message = "Label {LabelId} generated for order {OrderId}: {Format}, {SizeBytes} bytes, weight {WeightKg:F2} kg")]
    public static partial void LabelGenerated(
        this ILogger logger,
        string labelId,
        string orderId,
        string format,
        int sizeBytes,
        double weightKg);

    [LoggerMessage(
        EventId = LogEvents.Shipping.ShipmentDispatched,
        EventName = nameof(ShipmentDispatched),
        Level = LogLevel.Information,
        Message = "Order {OrderId} dispatched to {City}, {Province} via {Carrier}: tracking {TrackingNumber}")]
    public static partial void ShipmentDispatched(
        this ILogger logger,
        string orderId,
        string city,
        string province,
        string carrier,
        string trackingNumber);

    [LoggerMessage(
        EventId = LogEvents.Shipping.DeliveryEstimated,
        EventName = nameof(DeliveryEstimated),
        Level = LogLevel.Information,
        Message = "Delivery for order {OrderId} estimated {EstimatedDelivery:yyyy-MM-dd HH:mm} ({TransitDays} days, SLA met {SlaMet})")]
    public static partial void DeliveryEstimated(
        this ILogger logger,
        string orderId,
        DateTimeOffset estimatedDelivery,
        int transitDays,
        bool slaMet);
}
