namespace OrderFlow.Tests.Services;

public sealed class InventoryServiceTests
{
    [Test]
    public async Task Reserve_InStock_CreatesAReservationAndLogs3002()
    {
        // Arrange
        FakeLogger<InventoryService> logger = new();
        InventoryService inventory = new(logger, new FixedJitterSource());

        // Act
        ReservationResult result = inventory.Reserve(TestData.Order("ORD-1001"));

        // Assert
        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        FakeLogRecord created = await Assert.That(records.WithEventId(LogEvents.Inventory.ReservationCreated)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(result.IsReserved).IsTrue();
            await Assert.That(result.ReservationId).IsEqualTo("RES-1001-003");
            await Assert.That(created.Level).IsEqualTo(LogLevel.Information);
            await Assert.That(created.GetState("UnitCount")).IsEqualTo("3");
            await Assert.That(records.WithEventId(LogEvents.Inventory.StockLevelResolved)).Count().IsEqualTo(2);
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Inventory.InsufficientStock);
        }
    }

    [Test]
    public async Task Reserve_OutOfStock_LogsInsufficientStockThenABackorder()
    {
        // Arrange: ORD-1003 asks for 12 of a sku with 3 available
        FakeLogger<InventoryService> logger = new();
        InventoryService inventory = new(logger, new FixedJitterSource());

        // Act
        ReservationResult result = inventory.Reserve(TestData.Order("ORD-1003"));

        // Assert
        IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
        FakeLogRecord shortage = await Assert.That(records.WithEventId(LogEvents.Inventory.InsufficientStock)).HasSingleItem();
        FakeLogRecord backorder = await Assert.That(records.WithEventId(LogEvents.Inventory.BackorderCreated)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(result.IsReserved).IsFalse();
            await Assert.That(result.BackorderId).IsEqualTo("BO-1003-9");
            await Assert.That(result.ShortSku).IsEqualTo("SKU-RARE-9");
            await Assert.That(shortage.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(shortage.GetState("Shortfall")).IsEqualTo("9");
            await Assert.That(backorder.GetState("Quantity")).IsEqualTo("9");
            await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Inventory.ReservationCreated);
        }
    }

    [Test]
    public async Task Reserve_UnknownSku_IsTreatedAsOutOfStock()
    {
        // Arrange
        InventoryService inventory = new(new FakeLogger<InventoryService>(), new FixedJitterSource());
        Order order = TestData.Order("ORD-1001") with { Lines = [new OrderLine("SKU-NOPE", "Unknown", 1, 1m)] };

        // Act
        ReservationResult result = inventory.Reserve(order);

        // Assert
        await Assert.That(result.ShortSku).IsEqualTo("SKU-NOPE");
    }

    [Test]
    [Arguments("LT", "VNO-1", "baltics")]
    [Arguments("EE", "VNO-1", "baltics")]
    [Arguments("US", "NJ-3", "north-america")]
    [Arguments("CA", "NJ-3", "north-america")]
    [Arguments("DE", "AMS-2", "europe-west")]
    public async Task Reserve_RoutesToTheWarehouseForTheDestination(string country, string warehouse, string region)
    {
        // Arrange
        FakeLogger<InventoryService> logger = new();
        InventoryService inventory = new(logger, new FixedJitterSource());

        // Act
        ReservationResult result = inventory.Reserve(TestData.ShippedTo(country));

        // Assert
        FakeLogRecord routing = await Assert.That(logger.Collector.GetSnapshot().WithEventId(LogEvents.Inventory.WarehouseRoutingDecided)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(result.Warehouse).IsEqualTo(warehouse);
            await Assert.That(routing.GetState("Warehouse")).IsEqualTo(warehouse);
            await Assert.That(routing.GetState("Region")).IsEqualTo(region);
        }
    }

    [Test]
    public async Task Release_LogsTheReleaseWithItsReason()
    {
        // Arrange
        FakeLogger<InventoryService> logger = new();
        InventoryService inventory = new(logger, new FixedJitterSource());

        // Act
        inventory.Release(TestData.Order("ORD-1005"), "RES-1005-001", "payment-Declined");

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Inventory.ReservationReleased);
            await Assert.That(record.GetState("Reason")).IsEqualTo("payment-Declined");
        }
    }

    [Test]
    public async Task Release_WhenTheWarehouseRefuses_Logs3006AndRethrowsTheSameException()
    {
        // Arrange: ORD-1006 simulates a failing compensation
        FakeLogger<InventoryService> logger = new();
        InventoryService inventory = new(logger, new FixedJitterSource());

        // Act
        InvalidOperationException? thrown = await Assert
            .That(() => inventory.Release(TestData.Order("ORD-1006"), "RES-1006-008", "pipeline-failure"))
            .Throws<InvalidOperationException>();

        // Assert
        FakeLogRecord failed = await Assert.That(logger.Collector.GetSnapshot().WithEventId(LogEvents.Inventory.ReservationReleaseFailed)).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(failed.Level).IsEqualTo(LogLevel.Error);
            await Assert.That(failed.Exception).IsSameReferenceAs(thrown);
            await Assert.That(logger.Collector.GetSnapshot()).DoesNotContain(r => r.Id.Id == LogEvents.Inventory.ReservationReleased);
        }
    }

    [Test]
    public async Task Reserve_AndRelease_RejectANullOrder()
    {
        // Arrange
        InventoryService inventory = new(new FakeLogger<InventoryService>(), new FixedJitterSource());

        // Act and assert
        await Assert.That(() => inventory.Reserve(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => inventory.Release(null!, "RES-1", "reason")).Throws<ArgumentNullException>();
    }
}
