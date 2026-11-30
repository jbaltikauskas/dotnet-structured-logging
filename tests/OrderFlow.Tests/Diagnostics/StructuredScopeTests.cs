namespace OrderFlow.Tests.Diagnostics;

public sealed class StructuredScopeTests
{
    [Test]
    public async Task ToString_FormatsThePairsForTextFormatters()
    {
        // Arrange
        StructuredScope scope = new(new("OrderId", "ORD-1"), new("BatchSize", 7));

        // Act
        string text = scope.ToString();

        // Assert
        await Assert.That(text).IsEqualTo("OrderId=ORD-1, BatchSize=7");
    }

    [Test]
    public async Task Indexer_CountAndEnumerator_ExposeThePairsInOrder()
    {
        // Arrange
        StructuredScope scope = new(new("A", 1), new("B", 2));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(scope.Count).IsEqualTo(2);
            await Assert.That(scope[0].Key).IsEqualTo("A");
            await Assert.That(scope.Select(pair => pair.Key)).IsEquivalentTo(["A", "B"], CollectionOrdering.Matching);
            await Assert.That(((System.Collections.IEnumerable)scope).Cast<KeyValuePair<string, object>>().Count()).IsEqualTo(2);
        }
    }

    [Test]
    public async Task Constructor_CopiesTheInput_SoTheScopeIsImmutable()
    {
        // Arrange
        KeyValuePair<string, object>[] values = [new("OrderId", "ORD-1")];
        StructuredScope scope = new(values);

        // Act
        values[0] = new("OrderId", "CHANGED");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(scope[0].Value).IsEqualTo("ORD-1");
            await Assert.That(scope.ToString()).IsEqualTo("OrderId=ORD-1");
        }
    }

    [Test]
    public async Task Constructor_RejectsNull()
    {
        await Assert.That(() => new StructuredScope(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task EmptyScope_FormatsAsEmptyText()
    {
        await Assert.That(new StructuredScope().ToString()).IsEqualTo(string.Empty);
    }
}
