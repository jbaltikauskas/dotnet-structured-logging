namespace OrderFlow.Diagnostics;

/// <summary>
/// Immutable scope state that is both enumerable (so structured providers such as the JSON console
/// formatter surface each key) and nicely formatted (so text formatters print
/// <c>OrderId=ORD-1001, CustomerId=CUST-7</c> instead of a type name).
/// </summary>
public sealed class StructuredScope : IReadOnlyList<KeyValuePair<string, object>>
{
    private readonly KeyValuePair<string, object>[] _values;

    private readonly string _text;

    /// <summary>Creates a scope from the supplied key/value pairs.</summary>
    public StructuredScope(params KeyValuePair<string, object>[] values)
    {
        ArgumentNullException.ThrowIfNull(values);

        _values = [.. values];
        _text = string.Join(", ", _values.Select(static pair => $"{pair.Key}={pair.Value}"));
    }

    /// <inheritdoc />
    public KeyValuePair<string, object> this[int index] => _values[index];

    /// <inheritdoc />
    public int Count => _values.Length;

    /// <inheritdoc />
    public IEnumerator<KeyValuePair<string, object>> GetEnumerator() =>
        ((IEnumerable<KeyValuePair<string, object>>)_values).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _values.GetEnumerator();

    /// <inheritdoc />
    public override string ToString() => _text;
}
