namespace OrderFlow.Tests.Contracts;

/// <summary>
/// The events operations alert on. Literals on purpose (docs/10, section 3.1): an IDE rename
/// updates every <c>nameof</c>, so only a literal can notice it. Keep this list short; every row is
/// a promise to whoever owns the alert, dashboard or runbook.
/// </summary>
public sealed class PinnedEventTests
{
    [Test]
    [Arguments(2004, "OrderRejectedByValidation", LogLevel.Warning)]
    [Arguments(3006, "ReservationReleaseFailed", LogLevel.Error)]
    [Arguments(4004, "PaymentDeclinedByIssuer", LogLevel.Error)]
    [Arguments(4007, "CircuitBreakerOpened", LogLevel.Critical)]
    [Arguments(6005, "CompensationFailed", LogLevel.Error)]
    [Arguments(6006, "UnexpectedPipelineError", LogLevel.Critical)]
    [Arguments(1009, "UnhandledExceptionObserved", LogLevel.Critical)]
    public async Task AlertBearingEvents_KeepTheirIdNameAndLevel(int eventId, string eventName, LogLevel level)
    {
        // Arrange
        LoggerMessageAttribute attribute = LoggerMessageReflection.ForEventId(eventId).Attribute;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(attribute.EventName).IsEqualTo(eventName);
            await Assert.That(attribute.Level).IsEqualTo(level);
        }
    }

    [Test]
    public async Task OrderOutcomeRecorded_KeepsItsIdAndNameAndTakesTheLevelFromTheCaller()
    {
        // 6003 is the dynamic-level summary event: one id, four severities.
        AnnotatedLogMethod method = LoggerMessageReflection.ForEventId(6003);

        using (Assert.Multiple())
        {
            await Assert.That(method.Attribute.EventName).IsEqualTo("OrderOutcomeRecorded");
            await Assert.That(method.Attribute.Level).IsEqualTo(LogLevel.None);
            await Assert.That(method.Method.GetParameters().Select(parameter => parameter.ParameterType))
                .Contains(typeof(LogLevel));
        }
    }
}
