namespace OrderFlow.Tests.Contracts;

/// <summary>
/// The registry contract. The compiler does not stop two log methods from sharing one event id
/// (docs/04, section 7), so these tests do.
/// </summary>
public sealed class EventRegistryContractTests
{
    [Test]
    public async Task EveryLoggerMessage_HasAUniqueRegisteredEventIdAndName()
    {
        // Arrange
        IReadOnlyList<AnnotatedLogMethod> annotated = LoggerMessageReflection.All;

        // Assert
        await Assert.That(annotated).Count().IsEqualTo(LogEventCatalog.Count);
        await Assert.That(annotated.Select(item => item.Attribute.EventId).ToList()).HasDistinctItems();
        await Assert.That(annotated.Select(item => item.Attribute.EventName).ToList()).HasDistinctItems();
        await Assert.That(annotated).All(item => LogEventCatalog.Find(item.Attribute.EventId) is not null);
    }

    [Test]
    public async Task EveryLoggerMessage_DeclaresAnExplicitEventName()
    {
        // Without EventName, sinks fall back to the method name and a refactor changes the contract.
        await Assert.That(LoggerMessageReflection.All)
            .All(item => !string.IsNullOrWhiteSpace(item.Attribute.EventName));
    }

    [Test]
    public async Task EveryLoggerMessage_HasAFixedLevelOrTakesTheLevelFromTheCaller()
    {
        await Assert.That(LoggerMessageReflection.All).All(item =>
            item.Attribute.Level is not LogLevel.None
            || item.Method.GetParameters().Any(parameter => parameter.ParameterType == typeof(LogLevel)));
    }

    [Test]
    [Arguments(typeof(AppLog), nameof(LogEvents.Lifecycle))]
    [Arguments(typeof(IntakeLog), nameof(LogEvents.Intake))]
    [Arguments(typeof(InventoryLog), nameof(LogEvents.Inventory))]
    [Arguments(typeof(PaymentLog), nameof(LogEvents.Payment))]
    [Arguments(typeof(ShippingLog), nameof(LogEvents.Shipping))]
    [Arguments(typeof(PipelineLog), nameof(LogEvents.Pipeline))]
    [Arguments(typeof(AuditLog), nameof(LogEvents.Audit))]
    public async Task LogClass_OnlyUsesIdsFromItsOwnSubsystem(Type logClass, string subsystem)
    {
        // Arrange
        List<AnnotatedLogMethod> methods = [.. LoggerMessageReflection.All.Where(item => item.Method.DeclaringType == logClass)];

        // Assert
        await Assert.That(methods).IsNotEmpty();
        await Assert.That(methods).All(item => LogEventCatalog.Find(item.Attribute.EventId)!.Value.Subsystem == subsystem);
    }

    [Test]
    [Arguments(nameof(LogEvents.Lifecycle), 1000)]
    [Arguments(nameof(LogEvents.Intake), 2000)]
    [Arguments(nameof(LogEvents.Inventory), 3000)]
    [Arguments(nameof(LogEvents.Payment), 4000)]
    [Arguments(nameof(LogEvents.Shipping), 5000)]
    [Arguments(nameof(LogEvents.Pipeline), 6000)]
    [Arguments(nameof(LogEvents.Audit), 9000)]
    public async Task Subsystem_KeepsItsIdsInsideItsReservedRange(string subsystem, int rangeStart)
    {
        // Arrange
        List<LogEventDescriptor> descriptors = [.. LogEventCatalog.All.Where(descriptor => descriptor.Subsystem == subsystem)];

        // Assert
        await Assert.That(descriptors).IsNotEmpty();
        await Assert.That(descriptors).All(descriptor => descriptor.EventId >= rangeStart && descriptor.EventId <= rangeStart + 99);
    }

    [Test]
    public async Task Catalog_CoversExactlyTheSevenReservedSubsystems()
    {
        // Arrange
        string[] expected = ["Audit", "Inventory", "Intake", "Lifecycle", "Payment", "Pipeline", "Shipping"];

        // Act
        List<string> actual = [.. LogEventCatalog.All.Select(descriptor => descriptor.Subsystem).Distinct().Order(StringComparer.Ordinal)];

        // Assert
        await Assert.That(actual).IsEquivalentTo(expected);
    }
}
