namespace OrderFlow.Tests.Diagnostics;

public sealed class LogScopesTests
{
    [Test]
    public async Task NestedScopes_AreAttachedToRecordsLoggedInsideThem()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        using (logger.Order("ORD-1", "CUST-1", "corr-ord-1"))
        using (logger.Stage("validate", 1))
        {
            logger.ApplicationReady(1);
        }

        // Assert
        IReadOnlyList<object?> scopes = logger.Collector.LatestRecord.Scopes;
        using (Assert.Multiple())
        {
            await Assert.That(scopes).Count().IsEqualTo(2);
            await Assert.That(scopes[0]?.ToString()).IsEqualTo("OrderId=ORD-1, CustomerId=CUST-1, CorrelationId=corr-ord-1");
            await Assert.That(scopes[1]?.ToString()).IsEqualTo("Stage=validate, StageIndex=1");
        }
    }

    [Test]
    public async Task DisposedScopes_AreNotAttachedToLaterRecords()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        using (logger.Batch("BATCH-1", 7))
        {
            logger.ApplicationReady(1);
        }

        logger.ApplicationReady(2);

        // Assert
        await Assert.That(logger.Collector.LatestRecord.Scopes).IsEmpty();
    }

    [Test]
    public async Task Scopes_AreStructuredKeyValuePairs()
    {
        // Arrange
        FakeLogger logger = new();

        // Act
        using (logger.Attempt("pay-primary", 2))
        {
            logger.ApplicationReady(1);
        }

        // Assert: structured providers enumerate the pairs, so keys must survive
        var scope = (StructuredScope)logger.Collector.LatestRecord.Scopes[0]!;
        using (Assert.Multiple())
        {
            await Assert.That(scope.Select(pair => pair.Key)).IsEquivalentTo(["Gateway", "Attempt"], CollectionOrdering.Matching);
            await Assert.That(scope[1].Value).IsEqualTo(2);
        }
    }
}
