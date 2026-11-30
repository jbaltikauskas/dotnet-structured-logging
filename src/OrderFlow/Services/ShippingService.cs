namespace OrderFlow.Services;

/// <summary>Hands a reserved, paid order to a carrier.</summary>
public interface IShippingService
{
    /// <summary>Creates a label and dispatches the parcel.</summary>
    ShipmentResult Dispatch(Order order, string reservationId);
}

/// <inheritdoc cref="IShippingService" />
public sealed class ShippingService(ILogger<ShippingService> logger, IJitterSource jitter) : IShippingService
{
    /// <inheritdoc />
    public ShipmentResult Dispatch(Order order, string reservationId)
    {
        ArgumentNullException.ThrowIfNull(order);

        NormalizeAddress(order);

        (string carrier, string service, int transitDays, decimal quote) = SelectCarrier(order);

        logger.CarrierSelected(carrier, order.OrderId, service, quote, order.Currency, transitDays);

        if (order.Simulation.ShippingThrows)
        {
            throw new HttpRequestException(
                $"Carrier {carrier} label API returned 500 for reservation {reservationId}.");
        }

        double weightKg = order.UnitCount * 0.42;
        string labelId = $"LBL-{order.OrderId[^4..]}-{carrier[..3].ToUpperInvariant()}";

        logger.LabelGenerated(labelId, order.OrderId, "PDF/A", jitter.Next(48_000, 96_000), weightKg);

        string trackingNumber = $"{carrier[..2].ToUpperInvariant()}{order.OrderId[^4..]}{jitter.Next(100, 999)}LT";

        // camelCase parameters against PascalCase placeholders: the generator matches them
        // case-insensitively, so the structured state keeps City and Province.
        logger.ShipmentDispatched(
            order.OrderId,
            order.ShipTo.City,
            order.ShipTo.Province,
            carrier,
            trackingNumber);

        DateTimeOffset estimatedDelivery = DateTimeOffset.UtcNow.AddDays(transitDays);

        logger.DeliveryEstimated(order.OrderId, estimatedDelivery, transitDays, slaMet: transitDays <= 4);

        return new ShipmentResult(trackingNumber, carrier, service, estimatedDelivery, transitDays);
    }

    private void NormalizeAddress(Order order) =>
        logger.AddressNormalized(
            order.OrderId,
            order.ShipTo.City,
            order.ShipTo.Province,
            order.ShipTo.PostalCode,
            order.ShipTo.Country,
            jitter.NextDouble(0.86, 0.99));

    private (string Carrier, string Service, int TransitDays, decimal Quote) SelectCarrier(Order order) =>
        order.ShipTo.Country switch
        {
            "LT" or "LV" or "EE" => ("omniva", "parcel-locker", 2, 3.49m),
            "US" or "CA" => ("fedex", "international-economy", 7, 42.10m),
            _ => ("dhl", "express-worldwide", 4, 18.75m),
        };
}
