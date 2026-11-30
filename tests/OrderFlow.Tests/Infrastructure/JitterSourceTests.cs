namespace OrderFlow.Tests.Infrastructure;

public sealed class JitterSourceTests
{
    [Test]
    public async Task SameSeed_ProducesTheSameSequence()
    {
        // Arrange
        IOptions<OrderFlowOptions> options = TestData.Options(new OrderFlowOptions { Seed = 42 });
        JitterSource first = new(options);
        JitterSource second = new(options);

        // Act
        List<int> a = [.. Enumerable.Range(0, 20).Select(_ => first.Next(0, 1_000))];
        List<int> b = [.. Enumerable.Range(0, 20).Select(_ => second.Next(0, 1_000))];

        // Assert
        await Assert.That(a).IsEquivalentTo(b, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(5, 25)]
    [Arguments(0, 1)]
    public async Task Next_StaysInsideTheHalfOpenRange(int min, int max)
    {
        // Arrange
        JitterSource jitter = new(TestData.Options());

        // Act
        List<int> values = [.. Enumerable.Range(0, 200).Select(_ => jitter.Next(min, max))];

        // Assert
        await Assert.That(values).All(value => value >= min && value < max);
    }

    [Test]
    public async Task NextDouble_StaysInsideTheClosedRange()
    {
        // Arrange
        JitterSource jitter = new(TestData.Options());

        // Act
        List<double> values = [.. Enumerable.Range(0, 200).Select(_ => jitter.NextDouble(0.86, 0.99))];

        // Assert
        await Assert.That(values).All(value => value >= 0.86 && value <= 0.99);
    }
}
