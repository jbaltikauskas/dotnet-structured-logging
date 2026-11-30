namespace OrderFlow.Tests.Contracts;

public sealed class LogEventCatalogTests
{
    [Test]
    public async Task All_IsOrderedByEventId()
    {
        // Act
        List<int> ids = [.. LogEventCatalog.All.Select(descriptor => descriptor.EventId)];

        // Assert
        await Assert.That(ids).IsInOrder();
        await Assert.That(LogEventCatalog.All).Count().IsEqualTo(LogEventCatalog.Count);
    }

    [Test]
    public async Task Find_ReturnsTheDescriptor_ForADeclaredId()
    {
        // Act
        LogEventDescriptor? descriptor = LogEventCatalog.Find(LogEvents.Payment.PaymentDeclined);

        // Assert
        await Assert.That(descriptor).IsEqualTo(new LogEventDescriptor(4004, "PaymentDeclined", "Payment"));
    }

    [Test]
    [Arguments(0)]
    [Arguments(4242)]
    [Arguments(-1)]
    public async Task Find_ReturnsNull_ForAnUndeclaredId(int eventId)
    {
        await Assert.That(LogEventCatalog.Find(eventId)).IsNull();
    }

    [Test]
    public async Task NameOf_ReturnsTheConstantName_ForADeclaredId()
    {
        await Assert.That(LogEventCatalog.NameOf(LogEvents.Lifecycle.AppStarting)).IsEqualTo("AppStarting");
    }

    [Test]
    public async Task NameOf_ReturnsTheFallback_ForAnUndeclaredId()
    {
        using (Assert.Multiple())
        {
            await Assert.That(LogEventCatalog.NameOf(4242)).IsEqualTo("(unregistered)");
            await Assert.That(LogEventCatalog.NameOf(4242, "custom")).IsEqualTo("custom");
        }
    }
}
