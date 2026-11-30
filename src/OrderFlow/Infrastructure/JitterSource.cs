namespace OrderFlow.Infrastructure;

/// <summary>Deterministic pseudo-random values so every run produces identical log output.</summary>
public interface IJitterSource
{
    /// <summary>Returns a value in <c>[minInclusive, maxExclusive)</c>.</summary>
    int Next(int minInclusive, int maxExclusive);

    /// <summary>Returns a double in <c>[minInclusive, maxInclusive]</c>.</summary>
    double NextDouble(double minInclusive, double maxInclusive);
}

/// <summary>Seeded <see cref="Random"/> guarded by a lock, shared as a singleton.</summary>
/// <remarks>Creates the source from the configured seed.</remarks>
public sealed class JitterSource(IOptions<OrderFlowOptions> options) : IJitterSource
{
    private readonly Random _random = new(options.Value.Seed);
    private readonly Lock _gate = new();

    /// <inheritdoc />
    public int Next(int minInclusive, int maxExclusive)
    {
        lock (_gate)
        {
            return _random.Next(minInclusive, maxExclusive);
        }
    }

    /// <inheritdoc />
    public double NextDouble(double minInclusive, double maxInclusive)
    {
        lock (_gate)
        {
            return minInclusive + (_random.NextDouble() * (maxInclusive - minInclusive));
        }
    }
}
