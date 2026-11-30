namespace OrderFlow.Tests.Services;

public sealed class ShippingServiceTests
{
    [Test]
    public async Task Dispatch_LogsTheFulfilmentEventsInOrder()
    {
        // Arrange
        FakeLogger<ShippingService> logger = new();
        ShippingService shipping = new(logger, new FixedJitterSource());

        // Act
        ShipmentResult result = shipping.Dispatch(TestData.Order("ORD-1001"), "RES-1001-003");

        // Assert: one dispatch is sequential, so the order is part of the behaviour
        using (Assert.Multiple())
        {
            await Assert.That(logger.Collector.GetSnapshot().EventIds()).IsEquivalentTo(
                [
                    LogEvents.Shipping.AddressNormalized,
                    LogEvents.Shipping.CarrierSelected,
                    LogEvents.Shipping.LabelGenerated,
                    LogEvents.Shipping.ShipmentDispatched,
                    LogEvents.Shipping.DeliveryEstimated,
                ],
                CollectionOrdering.Matching);
            await Assert.That(result.TrackingNumber).IsEqualTo("OM1001100LT");
            await Assert.That(logger.Collector.GetSnapshot().WithEventId(LogEvents.Shipping.ShipmentDispatched)[0].GetState("TrackingNumber"))
                .IsEqualTo("OM1001100LT");
        }
    }

    [Test]
    [Arguments("LT", "omniva", "parcel-locker", 2, true)]
    [Arguments("DE", "dhl", "express-worldwide", 4, true)]
    [Arguments("US", "fedex", "international-economy", 7, false)]
    public async Task Dispatch_PicksTheCarrierAndSlaForTheDestination(
        string country, string carrier, string service, int transitDays, bool slaMet)
    {
        // Arrange
        FakeLogger<ShippingService> logger = new();
        ShippingService shipping = new(logger, new FixedJitterSource());

        // Act
        ShipmentResult result = shipping.Dispatch(TestData.ShippedTo(country), "RES-1");

        // Assert
        FakeLogRecord estimate = await Assert.That(logger.Collector.GetSnapshot().WithEventId(LogEvents.Shipping.DeliveryEstimated)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(result.Carrier).IsEqualTo(carrier);
            await Assert.That(result.Service).IsEqualTo(service);
            await Assert.That(result.TransitDays).IsEqualTo(transitDays);
            await Assert.That(estimate.GetState("SlaMet")).IsEqualTo(slaMet.ToString());
        }
    }

    [Test]
    public async Task Dispatch_WhenTheCarrierFails_ThrowsAfterCarrierSelectionAndLogsNoLabel()
    {
        // Arrange: ORD-1006 simulates a carrier API failure
        FakeLogger<ShippingService> logger = new();
        ShippingService shipping = new(logger, new FixedJitterSource());

        // Act
        await Assert.That(() => shipping.Dispatch(TestData.Order("ORD-1006"), "RES-1006-008"))
            .Throws<HttpRequestException>();

        // Assert
        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        using (Assert.Multiple())
        {
            await Assert.That(records.WithEventId(LogEvents.Shipping.CarrierSelected)).Count().IsEqualTo(1);
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Shipping.LabelGenerated);
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Shipping.ShipmentDispatched);
        }
    }

    [Test]
    public async Task Dispatch_RejectsANullOrder()
    {
        // Arrange
        ShippingService shipping = new(new FakeLogger<ShippingService>(), new FixedJitterSource());

        // Act and assert
        await Assert.That(() => shipping.Dispatch(null!, "RES-1")).Throws<ArgumentNullException>();
    }
}
