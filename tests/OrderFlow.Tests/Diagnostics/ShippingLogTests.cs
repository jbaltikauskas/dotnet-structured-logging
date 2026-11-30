namespace OrderFlow.Tests.Diagnostics;

public sealed class ShippingLogTests
{
    [Test]
    public async Task AddressNormalized_UsesThePascalCasePlaceholderNamesAsStateKeys()
    {
        // Arrange
        FakeLogger logger = new();

        // Act: the parameters are camelCase, the template placeholders PascalCase
        logger.AddressNormalized("ORD-1", "Vilnius", "VL", "01103", "LT", 0.9);

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.GetState("City")).IsEqualTo("Vilnius");
            await Assert.That(record.GetState("Province")).IsEqualTo("VL");
            await Assert.That(record.GetState("city")).IsNull();
            await Assert.That(record.Message).Contains("with confidence 90");
        }
    }

    [Test]
    public async Task DeliveryEstimated_FormatsTheDateToTheMinute()
    {
        // Arrange
        FakeLogger logger = new();
        DateTimeOffset estimate = new(2026, 12, 1, 14, 30, 45, TimeSpan.Zero);

        // Act
        logger.DeliveryEstimated("ORD-1", estimate, 2, slaMet: true);

        // Assert
        await Assert.That(logger.Collector.LatestRecord.Message).Contains("estimated 2026-12-01 14:30 (2 days");
    }
}
