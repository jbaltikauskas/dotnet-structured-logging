namespace OrderFlow.Diagnostics;

/// <summary>Identity of one counted log event.</summary>
/// <param name="EventId">Numeric event id.</param>
/// <param name="EventName">Event name as supplied by the logger, when present.</param>
/// <param name="Level">Severity the record was written at.</param>
/// <param name="Category">Logger category that produced the record.</param>
public readonly record struct LogEventKey(int EventId, string EventName, LogLevel Level, string Category);

/// <summary>One row of the audit report.</summary>
/// <param name="Key">The counted event identity.</param>
/// <param name="Count">How many records matched the identity.</param>
public readonly record struct LogEventAuditRow(LogEventKey Key, long Count);

/// <summary>
/// Thread-safe counter for every record that reaches the logging pipeline, keyed by event id,
/// event name, level and category. Feeds the end-of-run audit report, which is the quickest way to
/// see that each declared event id really fires and that nothing logs an unregistered id.
/// </summary>
public sealed class LogEventAuditSink
{
    private readonly ConcurrentDictionary<LogEventKey, long> _counts = new();

    /// <summary>Categories under this prefix are not counted, so the report cannot inflate itself.</summary>
    public const string IgnoredCategoryPrefix = "OrderFlow.Audit";

    /// <summary>Records one log entry.</summary>
    public void Record(string category, LogLevel level, EventId eventId)
    {
        if (category.StartsWith(IgnoredCategoryPrefix, StringComparison.Ordinal))
        {
            return;
        }

        LogEventKey key = new(
            eventId.Id,
            eventId.Name ?? LogEventCatalog.NameOf(eventId.Id, "(unnamed)"),
            level,
            category);

        _counts.AddOrUpdate(key, 1L, static (_, current) => current + 1L);
    }

    /// <summary>Total number of records counted.</summary>
    public long TotalRecords => _counts.Values.Sum();

    /// <summary>Distinct event ids seen.</summary>
    public int DistinctEventIds => _counts.Keys.Select(static key => key.EventId).Distinct().Count();

    /// <summary>Declared event ids that were never emitted during the run.</summary>
    public IReadOnlyList<LogEventDescriptor> UnusedEventIds()
    {
        HashSet<int> emitted = [.. _counts.Keys.Select(static key => key.EventId)];

        return [.. LogEventCatalog.All.Where(descriptor => !emitted.Contains(descriptor.EventId))];
    }

    /// <summary>
    /// Event ids emitted by this application's own categories that are not declared in
    /// <see cref="LogEvents"/>. Framework categories are excluded: their ids are not ours to own.
    /// </summary>
    public IReadOnlyList<LogEventKey> UnregisteredEventIds() =>
    [
        .. _counts.Keys
            .Where(static key => key.EventId is not 0
                && key.Category.StartsWith("OrderFlow", StringComparison.Ordinal)
                && LogEventCatalog.Find(key.EventId) is null)
            .DistinctBy(static key => (key.EventId, key.Category))
            .OrderBy(static key => key.EventId)
    ];

    /// <summary>Counts per level, including levels that never fired.</summary>
    public IReadOnlyDictionary<LogLevel, long> CountsByLevel()
    {
        Dictionary<LogLevel, long> byLevel = new()
        {
            [LogLevel.Trace] = 0,
            [LogLevel.Debug] = 0,
            [LogLevel.Information] = 0,
            [LogLevel.Warning] = 0,
            [LogLevel.Error] = 0,
            [LogLevel.Critical] = 0,
        };

        foreach ((LogEventKey key, long count) in _counts)
        {
            if (byLevel.TryGetValue(key.Level, out long existing))
            {
                byLevel[key.Level] = existing + count;
            }
        }

        return byLevel;
    }

    /// <summary>A stable snapshot of the counters, ordered by event id then category.</summary>
    public IReadOnlyList<LogEventAuditRow> Snapshot() =>
    [
        .. _counts
            .Select(static entry => new LogEventAuditRow(entry.Key, entry.Value))
            .OrderBy(static row => row.Key.EventId)
            .ThenBy(static row => row.Key.Level)
            .ThenBy(static row => row.Key.Category, StringComparer.Ordinal)
    ];
}
