namespace OrderFlow.Functions.Diagnostics;

/// <summary>
/// OpenTelemetry log processor that stamps <see cref="BuildInfo"/> onto every record at
/// <see cref="MinimumLevel"/> or above. Exporters see the values as ordinary attributes, so the Azure
/// Monitor exporter writes them to <c>customDimensions.AssemblyVersion</c>,
/// <c>customDimensions.FileVersion</c>, <c>customDimensions.VSTSBuildType</c> and
/// <c>customDimensions.VSTS.Build.Date</c> in Application Insights.
/// </summary>
/// <remarks>
/// This is the OpenTelemetry counterpart of the console app's
/// <c>ErrorEnrichingConsoleLoggerProvider</c>. Processors run in registration order, so register it
/// before any exporter. Records written by the Functions host process never pass through it.
/// </remarks>
public sealed class BuildInfoLogProcessor : BaseProcessor<LogRecord>
{
    /// <summary>Lowest level that receives the build attributes.</summary>
    public const LogLevel MinimumLevel = LogLevel.Error;

    private readonly KeyValuePair<string, object?>[] _buildAttributes;

    /// <summary>Creates a processor that adds <paramref name="buildInfo"/> to Error+ records.</summary>
    public BuildInfoLogProcessor(BuildInfo buildInfo)
    {
        ArgumentNullException.ThrowIfNull(buildInfo);

        _buildAttributes = [.. buildInfo.ToProperties().Select(static p => new KeyValuePair<string, object?>(p.Key, p.Value))];
    }

    /// <inheritdoc />
    public override void OnEnd(LogRecord data)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.LogLevel < MinimumLevel)
        {
            return;
        }

        // A new list, never the record's own: the existing attributes may be the source-generated
        // state struct, which other processors and exporters still read.
        List<KeyValuePair<string, object?>> attributes = [.. data.Attributes ?? [], .. _buildAttributes];
        data.Attributes = attributes;
    }
}
