namespace OrderFlow.Diagnostics;

/// <summary>
/// Prints what the logging pipeline actually did: every event id that fired, how often, at which
/// level and from which category, plus declared ids that never fired and emitted ids that are not
/// declared in <see cref="LogEvents"/>.
/// </summary>
public sealed class LogEventAuditReporter
{
    private readonly ILogger _logger;
    private readonly LogEventAuditSink _sink;

    /// <summary>Creates the reporter with a category the sink deliberately ignores.</summary>
    public LogEventAuditReporter(ILoggerFactory loggerFactory, LogEventAuditSink sink)
    {
        ArgumentNullException.ThrowIfNull(loggerFactory);

        _logger = loggerFactory.CreateLogger($"{LogEventAuditSink.IgnoredCategoryPrefix}.EventIds");
        _sink = sink;
    }

    /// <summary>Writes the audit report.</summary>
    public void Report()
    {
        long started = Stopwatch.GetTimestamp();

        IReadOnlyList<LogEventAuditRow> rows = _sink.Snapshot();
        IReadOnlyList<LogEventDescriptor> unused = _sink.UnusedEventIds();

        _logger.AuditReportStarted(_sink.DistinctEventIds, _sink.TotalRecords, unused.Count);

        foreach (LogEventAuditRow row in rows)
        {
            LogEventDescriptor? descriptor = LogEventCatalog.Find(row.Key.EventId);

            _logger.AuditRow(
                row.Key.EventId,
                row.Key.EventName,
                descriptor?.Subsystem ?? "-",
                row.Key.Level.ToString(),
                row.Count,
                row.Key.Category);
        }

        foreach (LogEventDescriptor descriptor in unused)
        {
            // The reporter's own records are excluded from the counters by design, so its ids are
            // labelled separately from ids that genuinely never fired during the run.
            string state = descriptor.Subsystem == nameof(LogEvents.Audit)
                ? "(not counted)"
                : "(not emitted)";

            _logger.AuditRow(descriptor.EventId, descriptor.Name, descriptor.Subsystem, state, 0, "-");
        }

        foreach (LogEventKey unregistered in _sink.UnregisteredEventIds())
        {
            _logger.EventIdCatalogMismatch(unregistered.EventId, unregistered.Category);
        }

        IReadOnlyDictionary<LogLevel, long> byLevel = _sink.CountsByLevel();

        _logger.AuditReportCompleted(
            byLevel[LogLevel.Trace],
            byLevel[LogLevel.Debug],
            byLevel[LogLevel.Information],
            byLevel[LogLevel.Warning],
            byLevel[LogLevel.Error],
            byLevel[LogLevel.Critical]);

        _logger.TimingProbe("audit-report", Stopwatch.GetElapsedTime(started).TotalSeconds);
    }
}
