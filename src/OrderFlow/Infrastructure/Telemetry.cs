namespace OrderFlow.Infrastructure;

/// <summary>
/// Activity plumbing. An <see cref="ActivityListener"/> has to be registered for
/// <see cref="ActivitySource.StartActivity(string, ActivityKind)"/> to produce a live activity;
/// once it does, the logging pipeline's <c>ActivityTrackingOptions</c> attaches TraceId, SpanId and
/// ParentId to every scope, which is how log records become correlatable.
/// </summary>
public static class Telemetry
{
    /// <summary>Name of the pipeline activity source.</summary>
    public const string ActivitySourceName = "OrderFlow.Pipeline";

    /// <summary>The pipeline activity source.</summary>
    public static ActivitySource Source { get; } = new(ActivitySourceName, "1.0.0");

    /// <summary>Registers a listener that samples every pipeline activity.</summary>
    public static ActivityListener RegisterListener()
    {
        ActivityListener listener = new()
        {
            ShouldListenTo = static source => source.Name == ActivitySourceName,
            Sample = static (ref _) =>
                ActivitySamplingResult.AllDataAndRecorded
        };

        ActivitySource.AddActivityListener(listener);

        return listener;
    }
}
