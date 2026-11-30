namespace OrderFlow.Functions.Tests.TestSupport;

/// <summary>
/// Exporter that copies what it receives. <see cref="LogRecord"/> instances are pooled and reused
/// by the SDK after export, so the attributes and scopes are copied out while the record is valid.
/// </summary>
public sealed class CapturingLogExporter : BaseExporter<LogRecord>
{
    public List<ExportedLog> Exported { get; } = [];

    public override ExportResult Export(in Batch<LogRecord> batch)
    {
        foreach (LogRecord record in batch)
        {
            Dictionary<string, object?> attributes = [];
            foreach (KeyValuePair<string, object?> attribute in record.Attributes ?? [])
            {
                attributes[attribute.Key] = attribute.Value;
            }

            Dictionary<string, object?> scopes = [];
            record.ForEachScope(
                static (scope, values) =>
                {
                    foreach (KeyValuePair<string, object?> item in scope)
                    {
                        values[item.Key] = item.Value;
                    }
                },
                scopes);

            Exported.Add(new ExportedLog(record.LogLevel, record.EventId.Id, attributes, scopes, record.FormattedMessage));
        }

        return ExportResult.Success;
    }

    public sealed record ExportedLog(
        LogLevel Level,
        int EventId,
        IReadOnlyDictionary<string, object?> Attributes,
        IReadOnlyDictionary<string, object?> Scopes,
        string? FormattedMessage);
}
