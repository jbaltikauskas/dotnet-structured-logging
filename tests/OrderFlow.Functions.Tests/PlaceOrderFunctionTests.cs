namespace OrderFlow.Functions.Tests;

public sealed class PlaceOrderFunctionTests
{
    [Test]
    [Arguments(PlaceOrderFunction.Outcome.Ok, HttpStatusCode.OK, FunctionsLogEvents.OrderReceived, LogLevel.Information)]
    [Arguments(PlaceOrderFunction.Outcome.Reject, HttpStatusCode.UnprocessableEntity, FunctionsLogEvents.OrderRejected, LogLevel.Error)]
    [Arguments(PlaceOrderFunction.Outcome.Crash, HttpStatusCode.ServiceUnavailable, FunctionsLogEvents.PaymentGatewayDown, LogLevel.Critical)]
    public async Task Process_LogsTheOutcomeAtItsLevel_AndReturnsTheMatchingStatus(
        PlaceOrderFunction.Outcome outcome,
        HttpStatusCode expectedStatus,
        int expectedLastEventId,
        LogLevel expectedLastLevel)
    {
        // Arrange
        FakeLogger<PlaceOrderFunction> logger = new();
        PlaceOrderFunction function = new(logger);

        // Act
        HttpStatusCode status = function.Process("ORD-1", outcome);

        // Assert
        FakeLogRecord first = logger.Collector.GetSnapshot()[0];
        FakeLogRecord last = logger.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(status).IsEqualTo(expectedStatus);
            await Assert.That(first.Id.Id).IsEqualTo(FunctionsLogEvents.OrderReceived);
            await Assert.That(last.Id.Id).IsEqualTo(expectedLastEventId);
            await Assert.That(last.Level).IsEqualTo(expectedLastLevel);
            await Assert.That(last.Scopes.OfType<StructuredScope>().Single().ToString()).IsEqualTo("OrderId=ORD-1");
        }
    }

    [Test]
    public async Task Process_Crash_AttachesTheGatewayException()
    {
        // Arrange
        FakeLogger<PlaceOrderFunction> logger = new();

        // Act
        new PlaceOrderFunction(logger).Process("ORD-2", PlaceOrderFunction.Outcome.Crash);

        // Assert
        await Assert.That(logger.LatestRecord.Exception).IsTypeOf<HttpRequestException>();
    }

    [Test]
    public async Task Process_RejectsABlankOrderId()
    {
        PlaceOrderFunction function = new(new FakeLogger<PlaceOrderFunction>());

        await Assert.That(() => function.Process(" ", PlaceOrderFunction.Outcome.Ok)).Throws<ArgumentException>();
    }

    [Test]
    [Arguments(null, PlaceOrderFunction.Outcome.Ok)]
    [Arguments("", PlaceOrderFunction.Outcome.Ok)]
    [Arguments("ok", PlaceOrderFunction.Outcome.Ok)]
    [Arguments("REJECT", PlaceOrderFunction.Outcome.Reject)]
    [Arguments("Crash", PlaceOrderFunction.Outcome.Crash)]
    public async Task TryParseOutcome_AcceptsKnownNamesCaseInsensitively(string? text, PlaceOrderFunction.Outcome expected)
    {
        bool parsed = PlaceOrderFunction.TryParseOutcome(text, out PlaceOrderFunction.Outcome outcome);

        using (Assert.Multiple())
        {
            await Assert.That(parsed).IsTrue();
            await Assert.That(outcome).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("explode")]
    [Arguments("7")]
    public async Task TryParseOutcome_RejectsUnknownNamesAndNumbers(string text)
    {
        await Assert.That(PlaceOrderFunction.TryParseOutcome(text, out _)).IsFalse();
    }
}
