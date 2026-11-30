namespace OrderFlow.Tests.Diagnostics;

public sealed class InventoryLogTests
{
    [Test]
    public async Task ReservationReleaseFailed_AttachesTheExceptionAtError()
    {
        // Arrange
        FakeLogger logger = new();
        InvalidOperationException failure = new("lock held");

        // Act
        new InventoryLog(logger).ReservationReleaseFailed(failure, "RES-1", "ORD-1");

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Inventory.ReservationReleaseFailed);
            await Assert.That(record.Level).IsEqualTo(LogLevel.Error);
            await Assert.That(record.Exception).IsSameReferenceAs(failure);
            await Assert.That(record.GetState("ReservationId")).IsEqualTo("RES-1");
        }
    }

    [Test]
    public async Task BackorderCreated_FormatsTheRestockDateAsIsoDate()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        new InventoryLog(logger).BackorderCreated("BO-1", "ORD-1", "SKU-1", 4, new DateOnly(2026, 12, 24));

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Inventory.BackorderCreated);
            await Assert.That(record.Message).Contains("expected restock 2026-12-24");
        }
    }
}
