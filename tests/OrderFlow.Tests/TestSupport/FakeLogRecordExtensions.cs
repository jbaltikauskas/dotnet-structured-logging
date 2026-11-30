namespace OrderFlow.Tests.TestSupport;

/// <summary>Lookup helpers over captured records. State is looked up by key, never by position.</summary>
internal static class FakeLogRecordExtensions
{
    /// <summary>Records carrying <paramref name="eventId"/>, in the order they were logged.</summary>
    public static IReadOnlyList<FakeLogRecord> WithEventId(this IEnumerable<FakeLogRecord> records, int eventId) =>
        [.. records.Where(record => record.Id.Id == eventId)];

    /// <summary>The stringified structured-state value for <paramref name="key"/>, or null when absent.</summary>
    public static string? GetState(this FakeLogRecord record, string key)
    {
        foreach (KeyValuePair<string, string?> pair in record.StructuredState ?? [])
        {
            if (pair.Key == key)
            {
                return pair.Value;
            }
        }

        return null;
    }

    /// <summary>The event ids of <paramref name="records"/>, in logging order.</summary>
    public static IReadOnlyList<int> EventIds(this IEnumerable<FakeLogRecord> records) =>
        [.. records.Select(static record => record.Id.Id)];
}
