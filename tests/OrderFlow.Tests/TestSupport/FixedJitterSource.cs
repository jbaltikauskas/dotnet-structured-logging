namespace OrderFlow.Tests.TestSupport;

/// <summary>
/// Always returns the lower bound, so ids, tracking numbers and delays derived from jitter are
/// predictable and the payment retries wait as little as the code allows.
/// </summary>
internal sealed class FixedJitterSource : IJitterSource
{
    public int Next(int minInclusive, int maxExclusive) => minInclusive;

    public double NextDouble(double minInclusive, double maxInclusive) => minInclusive;
}
